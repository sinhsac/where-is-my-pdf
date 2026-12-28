using WhereIsMyPdf.Core.Models;
using WhereIsMyPdf.Core.Services;
using Xunit;

namespace WhereIsMyPdf.Tests;

public sealed class SearchIndexStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SearchIndexStore _store;

    public SearchIndexStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wimp_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _store = new SearchIndexStore(Path.Combine(_tempDir, "test.db"));
        _store.Initialize();
    }

    public void Dispose()
    {
        _store.Dispose();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    [Fact]
    public void UpsertAndSearch_HandlesApostrophesAndVietnameseDiacritics()
    {
        string filePath = Path.Combine(_tempDir, "receipt_2026.pdf");
        _store.UpsertDocument(
            filePath,
            fileSizeBytes: 12345,
            lastModifiedUtc: DateTime.UtcNow,
            pageCount: 2,
            DocumentStatus.Indexed,
            errorMessage: null,
            new[]
            {
                new PdfPageText(1, "Hóa đơn giá trị gia tăng — Customer's receipt don't lose this copy."),
                new PdfPageText(2, "Total amount payable: $1,500.00 for Q4 software licensing.")
            });

        // Diacritic-insensitive Vietnamese query (including đ -> d)
        var viRes = _store.Search("hoa don");
        Assert.Single(viRes.Results);
        Assert.Equal(1, viRes.Results[0].PageNumber);
        Assert.Contains("«Hóa»", viRes.Results[0].Snippet);

        // Query with full Vietnamese diacritics also matches
        var viExactRes = _store.Search("hóa đơn");
        Assert.Single(viExactRes.Results);
        Assert.Equal(1, viExactRes.Results[0].PageNumber);

        // Filename search returns 1 clean hit per document instead of duplicating across all pages
        var fileRes = _store.Search("receipt_2026");
        Assert.Single(fileRes.Results);

        // Original un-modified Vietnamese text is preserved in pdf_pages for preview pane
        Assert.Contains("Hóa đơn", _store.GetPageText(viRes.Results[0].DocumentId, 1));

        // Apostrophe safety regression test (legacy SQLite query used to crash on ')
        var quoteRes = _store.Search("Customer's");
        Assert.Single(quoteRes.Results);
        Assert.Equal(1, quoteRes.Results[0].PageNumber);

        // Exact page-2 match
        var page2Res = _store.Search("\"software licensing\"");
        Assert.Single(page2Res.Results);
        Assert.Equal(2, page2Res.Results[0].PageNumber);
    }

    [Fact]
    public void Search_SupportsBooleanNotAndFolderFiltering()
    {
        string dirA = Path.Combine(_tempDir, "Invoices");
        string dirB = Path.Combine(_tempDir, "Drafts");

        _store.UpsertDocument(Path.Combine(dirA, "final.pdf"), 100, DateTime.UtcNow, 1, DocumentStatus.Indexed, null,
            new[] { new PdfPageText(1, "Invoice 2026 approved final payment") });
        _store.UpsertDocument(Path.Combine(dirB, "draft.pdf"), 100, DateTime.UtcNow, 1, DocumentStatus.Indexed, null,
            new[] { new PdfPageText(1, "Invoice 2026 draft pending review") });

        var notDraft = _store.Search("invoice NOT draft");
        Assert.Single(notDraft.Results);
        Assert.Equal("final.pdf", notDraft.Results[0].FileName);

        var onlyDraftsFolder = _store.Search("invoice", folderFilter: dirB);
        Assert.Single(onlyDraftsFolder.Results);
        Assert.Equal("draft.pdf", onlyDraftsFolder.Results[0].FileName);
    }

    [Fact]
    public void FolderFilter_IncludesDescendantsAndPreservesSiblingFoldersOnRemoval()
    {
        string folder = Path.Combine(_tempDir, "Invoices_100%");
        _store.UpsertWatchedFolder(folder, includeSubfolders: true);
        foreach (string path in new[]
        {
            Path.Combine(folder, "direct.pdf"),
            Path.Combine(folder, "2026", "Q1", "nested.pdf"),
            Path.Combine(folder + "%", "sibling.pdf"),
            Path.Combine(_tempDir, "InvoicesX100more", "2026", "other.pdf")
        })
        {
            _store.UpsertDocument(path, 100, DateTime.UtcNow, 1, DocumentStatus.Indexed, null,
                new[] { new PdfPageText(1, "Invoice") });
        }

        var expected = new[] { "direct.pdf", "nested.pdf" };
        var search = _store.Search("invoice", folderFilter: folder);
        Assert.Equal(expected, search.Results.Select(r => r.FileName).Order());

        var documents = _store.GetDocuments(folderFilter: folder + Path.DirectorySeparatorChar);
        Assert.Equal(expected, documents.Select(d => d.FileName).Order());

        _store.RemoveWatchedFolder(folder, alsoRemoveDocuments: true);
        var remaining = new[] { "other.pdf", "sibling.pdf" };
        Assert.Equal(remaining, _store.GetDocuments().Select(d => d.FileName).Order());
        Assert.Equal(remaining, _store.Search("invoice").Results.Select(r => r.FileName).Order());
    }

    [Fact]
    public void SearchHistory_DeduplicatesAndOrdersMostRecentFirst()
    {
        _store.RecordSearchHistory("first query");
        Thread.Sleep(15);
        _store.RecordSearchHistory("second query");
        Thread.Sleep(15);
        _store.RecordSearchHistory("first query");

        var history = _store.GetSearchHistory(10);
        Assert.Equal(2, history.Count);
        Assert.Equal("first query", history[0]);
        Assert.Equal("second query", history[1]);
    }
}
