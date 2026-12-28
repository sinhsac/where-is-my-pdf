using System.Diagnostics;
using System.Globalization;
using Microsoft.Data.Sqlite;
using WhereIsMyPdf.Core.Models;

namespace WhereIsMyPdf.Core.Services;

/// <summary>
/// Thread-safe SQLite + FTS5 full-text search index store for local PDF documents.
/// Uses parameterized queries everywhere and unicode61 diacritic-insensitive tokenization.
/// </summary>
public sealed class SearchIndexStore : IDisposable
{
    private readonly string _databasePath;
    private readonly string _connectionString;
    private readonly object _writeLock = new();

    public SearchIndexStore(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("Database path must not be empty.", nameof(databasePath));
        }

        _databasePath = databasePath;
        string? directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        };
        _connectionString = builder.ToString();
    }

    public string DatabasePath => _databasePath;

    private SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    public void Initialize()
    {
        lock (_writeLock)
        {
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                PRAGMA journal_mode = WAL;

                CREATE TABLE IF NOT EXISTS watched_folders (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    folder_path TEXT NOT NULL UNIQUE,
                    include_subfolders INTEGER NOT NULL DEFAULT 1,
                    last_scanned_utc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS documents (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    file_path TEXT NOT NULL UNIQUE,
                    file_name TEXT NOT NULL,
                    directory_path TEXT NOT NULL,
                    file_size INTEGER NOT NULL,
                    last_modified_utc TEXT NOT NULL,
                    page_count INTEGER NOT NULL DEFAULT 0,
                    status INTEGER NOT NULL DEFAULT 0,
                    error_message TEXT,
                    indexed_at_utc TEXT NOT NULL
                );

                CREATE INDEX IF NOT EXISTS idx_documents_directory ON documents(directory_path);
                CREATE INDEX IF NOT EXISTS idx_documents_status ON documents(status);
                CREATE INDEX IF NOT EXISTS idx_documents_modified ON documents(last_modified_utc);

                CREATE TABLE IF NOT EXISTS pdf_pages (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    document_id INTEGER NOT NULL,
                    page_number INTEGER NOT NULL,
                    content TEXT NOT NULL,
                    UNIQUE(document_id, page_number),
                    FOREIGN KEY(document_id) REFERENCES documents(id) ON DELETE CASCADE
                );

                CREATE INDEX IF NOT EXISTS idx_pdf_pages_doc ON pdf_pages(document_id);

                CREATE VIRTUAL TABLE IF NOT EXISTS pdf_pages_fts USING fts5(
                    page_id UNINDEXED,
                    document_id UNINDEXED,
                    page_number UNINDEXED,
                    file_name,
                    content,
                    tokenize = 'unicode61 remove_diacritics 2'
                );

                CREATE TABLE IF NOT EXISTS search_history (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    query_text TEXT NOT NULL UNIQUE,
                    searched_at_utc TEXT NOT NULL
                );
                """;
            cmd.ExecuteNonQuery();
        }
    }

    public DocumentStamp? GetDocumentStamp(string filePath)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, file_size, last_modified_utc, status
            FROM documents
            WHERE file_path = @path
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("@path", filePath);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return new DocumentStamp(
            reader.GetInt64(0),
            reader.GetInt64(1),
            ParseUtc(reader.GetString(2)),
            (DocumentStatus)reader.GetInt32(3));
    }

    public long UpsertDocument(
        string filePath,
        long fileSizeBytes,
        DateTime lastModifiedUtc,
        int pageCount,
        DocumentStatus status,
        string? errorMessage,
        IReadOnlyList<PdfPageText> pages)
    {
        string fileName = Path.GetFileName(filePath);
        string directoryPath = Path.GetDirectoryName(filePath) ?? string.Empty;
        string nowUtc = FormatUtc(DateTime.UtcNow);
        string modUtc = FormatUtc(lastModifiedUtc);

        lock (_writeLock)
        {
            using var conn = OpenConnection();
            using var tx = conn.BeginTransaction();

            long docId;
            using (var upsertCmd = conn.CreateCommand())
            {
                upsertCmd.Transaction = tx;
                upsertCmd.CommandText = """
                    INSERT INTO documents (
                        file_path, file_name, directory_path, file_size,
                        last_modified_utc, page_count, status, error_message, indexed_at_utc
                    ) VALUES (
                        @file_path, @file_name, @directory_path, @file_size,
                        @last_modified_utc, @page_count, @status, @error_message, @indexed_at_utc
                    )
                    ON CONFLICT(file_path) DO UPDATE SET
                        file_name = excluded.file_name,
                        directory_path = excluded.directory_path,
                        file_size = excluded.file_size,
                        last_modified_utc = excluded.last_modified_utc,
                        page_count = excluded.page_count,
                        status = excluded.status,
                        error_message = excluded.error_message,
                        indexed_at_utc = excluded.indexed_at_utc
                    RETURNING id;
                    """;
                upsertCmd.Parameters.AddWithValue("@file_path", filePath);
                upsertCmd.Parameters.AddWithValue("@file_name", fileName);
                upsertCmd.Parameters.AddWithValue("@directory_path", directoryPath);
                upsertCmd.Parameters.AddWithValue("@file_size", fileSizeBytes);
                upsertCmd.Parameters.AddWithValue("@last_modified_utc", modUtc);
                upsertCmd.Parameters.AddWithValue("@page_count", pageCount);
                upsertCmd.Parameters.AddWithValue("@status", (int)status);
                upsertCmd.Parameters.AddWithValue("@error_message", (object?)errorMessage ?? DBNull.Value);
                upsertCmd.Parameters.AddWithValue("@indexed_at_utc", nowUtc);

                docId = Convert.ToInt64(upsertCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            }

            // Clear old pages and FTS entries for this document
            using (var delFts = conn.CreateCommand())
            {
                delFts.Transaction = tx;
                delFts.CommandText = "DELETE FROM pdf_pages_fts WHERE document_id = @docId;";
                delFts.Parameters.AddWithValue("@docId", docId);
                delFts.ExecuteNonQuery();
            }

            using (var delPages = conn.CreateCommand())
            {
                delPages.Transaction = tx;
                delPages.CommandText = "DELETE FROM pdf_pages WHERE document_id = @docId;";
                delPages.Parameters.AddWithValue("@docId", docId);
                delPages.ExecuteNonQuery();
            }

            using var insertPage = conn.CreateCommand();
            insertPage.Transaction = tx;
            insertPage.CommandText = """
                INSERT INTO pdf_pages (document_id, page_number, content)
                VALUES (@docId, @pageNum, @content)
                RETURNING id;
                """;
            var pDocId = insertPage.Parameters.Add("@docId", SqliteType.Integer);
            var pPageNum = insertPage.Parameters.Add("@pageNum", SqliteType.Integer);
            var pContent = insertPage.Parameters.Add("@content", SqliteType.Text);

            using var insertFts = conn.CreateCommand();
            insertFts.Transaction = tx;
            insertFts.CommandText = """
                INSERT INTO pdf_pages_fts (page_id, document_id, page_number, file_name, content)
                VALUES (@pageId, @docId, @pageNum, @fileName, @content);
                """;
            var fPageId = insertFts.Parameters.Add("@pageId", SqliteType.Integer);
            var fDocId = insertFts.Parameters.Add("@docId", SqliteType.Integer);
            var fPageNum = insertFts.Parameters.Add("@pageNum", SqliteType.Integer);
            var fFileName = insertFts.Parameters.Add("@fileName", SqliteType.Text);
            var fContent = insertFts.Parameters.Add("@content", SqliteType.Text);

            bool insertedAnyFts = false;
            string ftsFileName = NormalizeForFts(fileName);
            foreach (var page in pages)
            {
                if (string.IsNullOrWhiteSpace(page.Text))
                {
                    continue;
                }

                pDocId.Value = docId;
                pPageNum.Value = page.PageNumber;
                pContent.Value = page.Text;
                long pageId = Convert.ToInt64(insertPage.ExecuteScalar(), CultureInfo.InvariantCulture);

                fPageId.Value = pageId;
                fDocId.Value = docId;
                fPageNum.Value = page.PageNumber;
                // Index filename only once per document so filename searches return 1 clean hit
                fFileName.Value = insertedAnyFts ? string.Empty : ftsFileName;
                fContent.Value = NormalizeForFts(page.Text);
                insertFts.ExecuteNonQuery();
                insertedAnyFts = true;
            }

            // Ensure scanned/empty/error PDFs are still searchable by file name
            if (!insertedAnyFts)
            {
                fPageId.Value = 0;
                fDocId.Value = docId;
                fPageNum.Value = 0;
                fFileName.Value = ftsFileName;
                fContent.Value = string.Empty;
                insertFts.ExecuteNonQuery();
            }

            tx.Commit();
            return docId;
        }
    }

    public SearchResponse Search(
        string rawQuery,
        string? folderFilter = null,
        SearchSortOrder sortOrder = SearchSortOrder.Relevance,
        int limit = 500)
    {
        var sw = Stopwatch.StartNew();
        string ftsQuery = FtsQueryParser.BuildFtsQuery(rawQuery);
        if (string.IsNullOrEmpty(ftsQuery))
        {
            sw.Stop();
            return new SearchResponse(Array.Empty<SearchResult>(), sw.ElapsedMilliseconds, string.Empty, false);
        }

        try
        {
            var results = ExecuteSearchQuery(ftsQuery, folderFilter, sortOrder, limit);
            sw.Stop();
            return new SearchResponse(results, sw.ElapsedMilliseconds, ftsQuery, false);
        }
        catch (SqliteException)
        {
            string fallback = FtsQueryParser.BuildSafeLiteralQuery(rawQuery);
            if (string.IsNullOrEmpty(fallback))
            {
                sw.Stop();
                return new SearchResponse(Array.Empty<SearchResult>(), sw.ElapsedMilliseconds, string.Empty, true);
            }

            var results = ExecuteSearchQuery(fallback, folderFilter, sortOrder, limit);
            sw.Stop();
            return new SearchResponse(results, sw.ElapsedMilliseconds, fallback, true);
        }
    }

    private List<SearchResult> ExecuteSearchQuery(
        string ftsQuery,
        string? folderFilter,
        SearchSortOrder sortOrder,
        int limit)
    {
        string orderBy = sortOrder switch
        {
            SearchSortOrder.ModifiedDesc => "d.last_modified_utc DESC, rank ASC",
            SearchSortOrder.FileNameAsc => "d.file_name COLLATE NOCASE ASC, f.page_number ASC",
            SearchSortOrder.PageAsc => "f.page_number ASC, rank ASC",
            _ => "rank ASC, d.last_modified_utc DESC"
        };

        bool hasFolder = !string.IsNullOrWhiteSpace(folderFilter);
        string folderClause = hasFolder
            ? "AND (d.directory_path = @folderExact OR d.directory_path LIKE @folderPrefix ESCAPE '\\')"
            : string.Empty;

        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            SELECT
                d.id,
                d.file_path,
                d.file_name,
                d.directory_path,
                f.page_number,
                d.page_count,
                snippet(pdf_pages_fts, 4, '«', '»', '…', 24) AS match_snippet,
                bm25(pdf_pages_fts, 0.0, 0.0, 0.0, 3.0, 1.0) AS rank,
                d.file_size,
                d.last_modified_utc,
                d.status
            FROM pdf_pages_fts f
            INNER JOIN documents d ON d.id = f.document_id
            WHERE pdf_pages_fts MATCH @query
            {folderClause}
            ORDER BY {orderBy}
            LIMIT @limit;
            """;

        cmd.Parameters.AddWithValue("@query", ftsQuery);
        cmd.Parameters.AddWithValue("@limit", limit);

        if (hasFolder)
        {
            string normalizedFolder = folderFilter!.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            cmd.Parameters.AddWithValue("@folderExact", normalizedFolder);
            cmd.Parameters.AddWithValue("@folderPrefix", BuildFolderPrefix(normalizedFolder));
        }

        var results = new List<SearchResult>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string snippet = reader.IsDBNull(6) ? string.Empty : reader.GetString(6);
            results.Add(new SearchResult(
                DocumentId: reader.GetInt64(0),
                FilePath: reader.GetString(1),
                FileName: reader.GetString(2),
                DirectoryPath: reader.GetString(3),
                PageNumber: reader.GetInt32(4),
                PageCount: reader.GetInt32(5),
                Snippet: snippet.Replace('\n', ' ').Trim(),
                Rank: reader.GetDouble(7),
                FileSizeBytes: reader.GetInt64(8),
                LastModifiedUtc: ParseUtc(reader.GetString(9)),
                Status: (DocumentStatus)reader.GetInt32(10)));
        }

        return results;
    }

    public IReadOnlyList<PdfDocumentRecord> GetDocuments(
        DocumentStatus? statusFilter = null,
        string? folderFilter = null,
        int limit = 2000)
    {
        var clauses = new List<string>();
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();

        if (statusFilter.HasValue)
        {
            clauses.Add("status = @status");
            cmd.Parameters.AddWithValue("@status", (int)statusFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(folderFilter))
        {
            string normalizedFolder = folderFilter.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            clauses.Add("(directory_path = @folderExact OR directory_path LIKE @folderPrefix ESCAPE '\\')");
            cmd.Parameters.AddWithValue("@folderExact", normalizedFolder);
            cmd.Parameters.AddWithValue("@folderPrefix", BuildFolderPrefix(normalizedFolder));
        }

        string where = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : string.Empty;
        cmd.CommandText = $"""
            SELECT id, file_path, file_name, directory_path, file_size,
                   last_modified_utc, page_count, status, error_message, indexed_at_utc
            FROM documents
            {where}
            ORDER BY last_modified_utc DESC
            LIMIT @limit;
            """;
        cmd.Parameters.AddWithValue("@limit", limit);

        var list = new List<PdfDocumentRecord>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new PdfDocumentRecord(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt64(4),
                ParseUtc(reader.GetString(5)),
                reader.GetInt32(6),
                (DocumentStatus)reader.GetInt32(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                ParseUtc(reader.GetString(9))));
        }

        return list;
    }

    public string GetPageText(long documentId, int pageNumber)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        if (pageNumber <= 0)
        {
            cmd.CommandText = """
                SELECT content
                FROM pdf_pages
                WHERE document_id = @docId
                ORDER BY page_number ASC
                LIMIT 1;
                """;
            cmd.Parameters.AddWithValue("@docId", documentId);
        }
        else
        {
            cmd.CommandText = """
                SELECT content
                FROM pdf_pages
                WHERE document_id = @docId AND page_number = @pageNum
                LIMIT 1;
                """;
            cmd.Parameters.AddWithValue("@docId", documentId);
            cmd.Parameters.AddWithValue("@pageNum", pageNumber);
        }

        object? result = cmd.ExecuteScalar();
        return result is string text ? text : string.Empty;
    }

    public IndexStats GetStats()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                COUNT(*),
                COALESCE(SUM(CASE WHEN status = 0 THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN status = 1 THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN status = 2 THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(page_count), 0),
                COALESCE(SUM(file_size), 0)
            FROM documents;
            """;

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return new IndexStats(0, 0, 0, 0, 0, 0);
        }

        return new IndexStats(
            reader.GetInt32(0),
            reader.GetInt32(1),
            reader.GetInt32(2),
            reader.GetInt32(3),
            reader.GetInt32(4),
            reader.GetInt64(5));
    }

    public void UpsertWatchedFolder(string folderPath, bool includeSubfolders)
    {
        string normalized = folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        lock (_writeLock)
        {
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO watched_folders (folder_path, include_subfolders, last_scanned_utc)
                VALUES (@path, @sub, @now)
                ON CONFLICT(folder_path) DO UPDATE SET
                    include_subfolders = excluded.include_subfolders,
                    last_scanned_utc = excluded.last_scanned_utc;
                """;
            cmd.Parameters.AddWithValue("@path", normalized);
            cmd.Parameters.AddWithValue("@sub", includeSubfolders ? 1 : 0);
            cmd.Parameters.AddWithValue("@now", FormatUtc(DateTime.UtcNow));
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<WatchedFolderRecord> GetWatchedFolders()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, folder_path, include_subfolders, last_scanned_utc
            FROM watched_folders
            ORDER BY folder_path COLLATE NOCASE ASC;
            """;

        var list = new List<WatchedFolderRecord>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new WatchedFolderRecord(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetInt32(2) != 0,
                ParseUtc(reader.GetString(3))));
        }
        return list;
    }

    public void RemoveWatchedFolder(string folderPath, bool alsoRemoveDocuments)
    {
        string normalized = folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        lock (_writeLock)
        {
            using var conn = OpenConnection();
            using var tx = conn.BeginTransaction();

            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "DELETE FROM watched_folders WHERE folder_path = @path;";
                cmd.Parameters.AddWithValue("@path", normalized);
                cmd.ExecuteNonQuery();
            }

            if (alsoRemoveDocuments)
            {
                string prefix = BuildFolderPrefix(normalized);

                using (var ftsDel = conn.CreateCommand())
                {
                    ftsDel.Transaction = tx;
                    ftsDel.CommandText = """
                        DELETE FROM pdf_pages_fts
                        WHERE document_id IN (
                            SELECT id FROM documents
                            WHERE directory_path = @exact OR directory_path LIKE @prefix ESCAPE '\'
                        );
                        """;
                    ftsDel.Parameters.AddWithValue("@exact", normalized);
                    ftsDel.Parameters.AddWithValue("@prefix", prefix);
                    ftsDel.ExecuteNonQuery();
                }

                using (var docDel = conn.CreateCommand())
                {
                    docDel.Transaction = tx;
                    docDel.CommandText = """
                        DELETE FROM documents
                        WHERE directory_path = @exact OR directory_path LIKE @prefix ESCAPE '\';
                        """;
                    docDel.Parameters.AddWithValue("@exact", normalized);
                    docDel.Parameters.AddWithValue("@prefix", prefix);
                    docDel.ExecuteNonQuery();
                }
            }

            tx.Commit();
        }
    }

    public int PruneMissingFiles()
    {
        var missingIds = new List<long>();
        using (var conn = OpenConnection())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT id, file_path FROM documents;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                long id = reader.GetInt64(0);
                string path = reader.GetString(1);
                if (!File.Exists(path))
                {
                    missingIds.Add(id);
                }
            }
        }

        if (missingIds.Count == 0)
        {
            return 0;
        }

        lock (_writeLock)
        {
            using var conn = OpenConnection();
            using var tx = conn.BeginTransaction();

            using var delFts = conn.CreateCommand();
            delFts.Transaction = tx;
            delFts.CommandText = "DELETE FROM pdf_pages_fts WHERE document_id = @id;";
            var pFts = delFts.Parameters.Add("@id", SqliteType.Integer);

            using var delDoc = conn.CreateCommand();
            delDoc.Transaction = tx;
            delDoc.CommandText = "DELETE FROM documents WHERE id = @id;";
            var pDoc = delDoc.Parameters.Add("@id", SqliteType.Integer);

            foreach (long id in missingIds)
            {
                pFts.Value = id;
                delFts.ExecuteNonQuery();
                pDoc.Value = id;
                delDoc.ExecuteNonQuery();
            }

            tx.Commit();
        }

        return missingIds.Count;
    }

    public void RecordSearchHistory(string queryText)
    {
        string trimmed = queryText.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return;
        }

        lock (_writeLock)
        {
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO search_history (query_text, searched_at_utc)
                VALUES (@q, @now)
                ON CONFLICT(query_text) DO UPDATE SET searched_at_utc = excluded.searched_at_utc;
                """;
            cmd.Parameters.AddWithValue("@q", trimmed);
            cmd.Parameters.AddWithValue("@now", FormatUtc(DateTime.UtcNow));
            cmd.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<string> GetSearchHistory(int limit = 25)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT query_text
            FROM search_history
            ORDER BY searched_at_utc DESC
            LIMIT @limit;
            """;
        cmd.Parameters.AddWithValue("@limit", limit);

        var items = new List<string>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            items.Add(reader.GetString(0));
        }
        return items;
    }

    public void ClearIndex()
    {
        lock (_writeLock)
        {
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM pdf_pages_fts;
                DELETE FROM pdf_pages;
                DELETE FROM documents;
                DELETE FROM watched_folders;
                VACUUM;
                """;
            cmd.ExecuteNonQuery();
        }
    }

    private static string NormalizeForFts(string text)
    {
        return text.Replace('đ', 'd').Replace('Đ', 'D');
    }

    private static string BuildFolderPrefix(string normalizedFolder)
    {
        // Escape the directory separator too so a Windows '\' does not escape the trailing '%' wildcard.
        return EscapeLike(normalizedFolder + Path.DirectorySeparatorChar) + "%";
    }

    private static string EscapeLike(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("%", "\\%")
            .Replace("_", "\\_");
    }

    private static string FormatUtc(DateTime dt)
    {
        return dt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
    }

    private static DateTime ParseUtc(string value)
    {
        return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
            ? dt.ToUniversalTime()
            : DateTime.MinValue;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
    }
}
