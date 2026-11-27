namespace WhereIsMyPdf.Core.Models;

public enum DocumentStatus
{
    Indexed = 0,
    NoTextScanned = 1,
    Error = 2,
    Missing = 3
}

public enum SearchSortOrder
{
    Relevance = 0,
    ModifiedDesc = 1,
    FileNameAsc = 2,
    PageAsc = 3
}

public sealed record PdfPageText(int PageNumber, string Text);

public sealed record PdfExtractionResult(
    int PageCount,
    IReadOnlyList<PdfPageText> Pages,
    bool HasExtractableText);

public sealed record PdfDocumentRecord(
    long Id,
    string FilePath,
    string FileName,
    string DirectoryPath,
    long FileSizeBytes,
    DateTime LastModifiedUtc,
    int PageCount,
    DocumentStatus Status,
    string? ErrorMessage,
    DateTime IndexedAtUtc);

public sealed record DocumentStamp(
    long Id,
    long FileSizeBytes,
    DateTime LastModifiedUtc,
    DocumentStatus Status);

public sealed record WatchedFolderRecord(
    long Id,
    string FolderPath,
    bool IncludeSubfolders,
    DateTime LastScannedUtc);

public sealed record SearchResult(
    long DocumentId,
    string FilePath,
    string FileName,
    string DirectoryPath,
    int PageNumber,
    int PageCount,
    string Snippet,
    double Rank,
    long FileSizeBytes,
    DateTime LastModifiedUtc,
    DocumentStatus Status);

public sealed record SearchResponse(
    IReadOnlyList<SearchResult> Results,
    long ElapsedMilliseconds,
    string NormalizedQuery,
    bool UsedFallbackQuery);

public sealed record IndexStats(
    int TotalDocuments,
    int IndexedDocuments,
    int ScannedNoTextDocuments,
    int ErrorDocuments,
    int TotalPages,
    long TotalSizeBytes);

public sealed record IndexingProgress(
    int TotalFiles,
    int ProcessedFiles,
    int IndexedCount,
    int SkippedCount,
    int ScannedNoTextCount,
    int ErrorCount,
    string CurrentFile);

public sealed record IndexingSummary(
    string SourceLabel,
    int TotalFiles,
    int IndexedCount,
    int SkippedCount,
    int ScannedNoTextCount,
    int ErrorCount,
    TimeSpan Elapsed,
    bool WasCancelled);
