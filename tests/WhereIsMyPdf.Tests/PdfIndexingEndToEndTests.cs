using System.Text;
using WhereIsMyPdf.Core.Models;
using WhereIsMyPdf.Core.Services;
using Xunit;

namespace WhereIsMyPdf.Tests;

public sealed class PdfIndexingEndToEndTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _pdfDir;
    private readonly SearchIndexStore _store;
    private readonly FolderIndexer _indexer;

    public PdfIndexingEndToEndTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wimp_e2e_{Guid.NewGuid():N}");
        _pdfDir = Path.Combine(_tempDir, "pdfs");
        Directory.CreateDirectory(_pdfDir);

        _store = new SearchIndexStore(Path.Combine(_tempDir, "index.db"));
        _store.Initialize();
        _indexer = new FolderIndexer(_store);
    }

    public void Dispose()
    {
        _store.Dispose();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    [Fact]
    public async Task IndexFolderAsync_ExtractsRealPdf_SkipsUnchanged_DetectsScanned_AndPrunesMissing()
    {
        string textPdf = Path.Combine(_pdfDir, "contract_2026.pdf");
        string scannedPdf = Path.Combine(_pdfDir, "scanned_blank.pdf");

        File.WriteAllBytes(textPdf, CreateMinimalPdf("Confidential Master Service Agreement 2026"));
        File.WriteAllBytes(scannedPdf, CreateMinimalPdf(string.Empty));

        // First scan: indexes textPdf and flags scannedPdf as NoTextScanned
        var first = await _indexer.IndexFolderAsync(_pdfDir);
        Assert.Equal(2, first.TotalFiles);
        Assert.Equal(1, first.IndexedCount);
        Assert.Equal(1, first.ScannedNoTextCount);
        Assert.Equal(0, first.ErrorCount);

        // FTS5 finds real extracted PDF text
        var search = _store.Search("Master Service Agreement");
        Assert.Single(search.Results);
        Assert.Equal("contract_2026.pdf", search.Results[0].FileName);
        Assert.Equal(1, search.Results[0].PageNumber);

        // Filename search still locates scanned PDFs
        var scannedSearch = _store.Search("scanned_blank");
        Assert.Single(scannedSearch.Results);
        Assert.Equal(DocumentStatus.NoTextScanned, scannedSearch.Results[0].Status);

        // Second scan without changes skips both files
        var second = await _indexer.IndexFolderAsync(_pdfDir);
        Assert.Equal(2, second.SkippedCount);
        Assert.Equal(0, second.IndexedCount);

        // Deleting a PDF on disk and pruning removes it from the index
        File.Delete(scannedPdf);
        int pruned = _store.PruneMissingFiles();
        Assert.Equal(1, pruned);
        Assert.Equal(1, _store.GetStats().TotalDocuments);
    }

    /// <summary>
    /// Generates a valid single-page PDF 1.4 binary with optional ASCII text so PdfPig can parse it.
    /// </summary>
    private static byte[] CreateMinimalPdf(string text)
    {
        string escaped = text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
        string contentStream = string.IsNullOrEmpty(escaped)
            ? string.Empty
            : $"BT /F1 12 Tf 72 720 Td ({escaped}) Tj ET";

        var objects = new List<string>
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>\nendobj\n",
            $"4 0 obj\n<< /Length {Encoding.ASCII.GetByteCount(contentStream)} >>\nstream\n{contentStream}\nendstream\nendobj\n",
            "5 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\n"
        };

        using var ms = new MemoryStream();
        void WriteAscii(string s)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(s);
            ms.Write(bytes, 0, bytes.Length);
        }

        WriteAscii("%PDF-1.4\n");
        var offsets = new List<long> { 0 };
        foreach (string obj in objects)
        {
            offsets.Add(ms.Position);
            WriteAscii(obj);
        }

        long xrefPos = ms.Position;
        WriteAscii($"xref\n0 {objects.Count + 1}\n");
        WriteAscii("0000000000 65535 f \n");
        for (int i = 1; i < offsets.Count; i++)
        {
            WriteAscii($"{offsets[i]:D10} 00000 n \n");
        }

        WriteAscii($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");
        return ms.ToArray();
    }
}
