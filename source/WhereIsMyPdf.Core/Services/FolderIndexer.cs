using System.Diagnostics;
using WhereIsMyPdf.Core.Models;

namespace WhereIsMyPdf.Core.Services;

/// <summary>
/// Recursively discovers and incrementally indexes PDF files into <see cref="SearchIndexStore"/>.
/// </summary>
public sealed class FolderIndexer
{
    private readonly SearchIndexStore _store;
    private readonly PdfTextExtractor _extractor;

    public FolderIndexer(SearchIndexStore store, PdfTextExtractor? extractor = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _extractor = extractor ?? new PdfTextExtractor();
    }

    public Task<IndexingSummary> IndexFolderAsync(
        string folderPath,
        bool includeSubfolders = true,
        bool forceReindex = false,
        IProgress<IndexingProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            throw new DirectoryNotFoundException($"Folder not found: {folderPath}");
        }

        return Task.Run(() =>
        {
            var options = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = includeSubfolders,
                MatchCasing = MatchCasing.CaseInsensitive,
                AttributesToSkip = FileAttributes.ReparsePoint
            };

            var files = Directory.EnumerateFiles(folderPath, "*.pdf", options).ToList();
            _store.UpsertWatchedFolder(folderPath, includeSubfolders);
            return IndexFilesCore(folderPath, files, forceReindex, progress, cancellationToken);
        }, cancellationToken);
    }

    public Task<IndexingSummary> IndexFilesAsync(
        IEnumerable<string> pdfPaths,
        bool forceReindex = false,
        IProgress<IndexingProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var files = pdfPaths
            .Where(p => !string.IsNullOrWhiteSpace(p)
                        && p.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                        && File.Exists(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Task.Run(
            () => IndexFilesCore($"{files.Count} file(s)", files, forceReindex, progress, cancellationToken),
            cancellationToken);
    }

    private IndexingSummary IndexFilesCore(
        string sourceLabel,
        List<string> files,
        bool forceReindex,
        IProgress<IndexingProgress>? progress,
        CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        int total = files.Count;
        int processed = 0;
        int indexed = 0;
        int skipped = 0;
        int scannedNoText = 0;
        int errors = 0;
        bool cancelled = false;

        foreach (string filePath in files)
        {
            if (ct.IsCancellationRequested)
            {
                cancelled = true;
                break;
            }

            try
            {
                var info = new FileInfo(filePath);
                if (!info.Exists)
                {
                    processed++;
                    continue;
                }

                long size = info.Length;
                DateTime modUtc = TrimToSeconds(info.LastWriteTimeUtc);

                if (!forceReindex)
                {
                    var existing = _store.GetDocumentStamp(filePath);
                    if (existing is not null
                        && existing.Status != DocumentStatus.Error
                        && existing.FileSizeBytes == size
                        && Math.Abs((TrimToSeconds(existing.LastModifiedUtc) - modUtc).TotalSeconds) < 2)
                    {
                        skipped++;
                        processed++;
                        progress?.Report(new IndexingProgress(total, processed, indexed, skipped, scannedNoText, errors, info.Name));
                        continue;
                    }
                }

                var extracted = _extractor.Extract(filePath);
                var status = extracted.HasExtractableText
                    ? DocumentStatus.Indexed
                    : DocumentStatus.NoTextScanned;

                _store.UpsertDocument(
                    filePath,
                    size,
                    modUtc,
                    extracted.PageCount,
                    status,
                    errorMessage: null,
                    extracted.Pages);

                if (status == DocumentStatus.Indexed)
                {
                    indexed++;
                }
                else
                {
                    scannedNoText++;
                }
            }
            catch (Exception ex)
            {
                errors++;
                try
                {
                    var info = new FileInfo(filePath);
                    _store.UpsertDocument(
                        filePath,
                        info.Exists ? info.Length : 0,
                        info.Exists ? TrimToSeconds(info.LastWriteTimeUtc) : DateTime.UtcNow,
                        pageCount: 0,
                        DocumentStatus.Error,
                        ex.Message,
                        Array.Empty<PdfPageText>());
                }
                catch
                {
                    // Swallow secondary persistence error during error recording
                }
            }

            processed++;
            progress?.Report(new IndexingProgress(
                total,
                processed,
                indexed,
                skipped,
                scannedNoText,
                errors,
                Path.GetFileName(filePath)));
        }

        sw.Stop();
        return new IndexingSummary(sourceLabel, total, indexed, skipped, scannedNoText, errors, sw.Elapsed, cancelled);
    }

    private static DateTime TrimToSeconds(DateTime dt)
    {
        var utc = dt.ToUniversalTime();
        return new DateTime(utc.Year, utc.Month, utc.Day, utc.Hour, utc.Minute, utc.Second, DateTimeKind.Utc);
    }
}
