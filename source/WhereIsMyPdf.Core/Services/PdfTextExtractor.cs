using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using WhereIsMyPdf.Core.Models;

namespace WhereIsMyPdf.Core.Services;

/// <summary>
/// Extracts clean, reading-order page-by-page text from PDF files using PdfPig (Apache-2.0).
/// </summary>
public sealed class PdfTextExtractor
{
    public PdfExtractionResult Extract(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path must not be empty.", nameof(filePath));
        }

        using var document = PdfDocument.Open(filePath);
        int pageCount = document.NumberOfPages;
        var pages = new List<PdfPageText>(pageCount);
        bool hasAnyText = false;

        foreach (var page in document.GetPages())
        {
            string rawText;
            try
            {
                rawText = ContentOrderTextExtractor.GetText(page);
            }
            catch
            {
                rawText = page.Text ?? string.Empty;
            }

            string normalized = NormalizeText(rawText);
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                hasAnyText = true;
            }

            pages.Add(new PdfPageText(page.Number, normalized));
        }

        return new PdfExtractionResult(pageCount, pages, hasAnyText);
    }

    private static string NormalizeText(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(input.Length);
        bool previousWasSpace = false;
        int consecutiveNewLines = 0;

        foreach (char c in input)
        {
            if (c == '\0')
            {
                continue;
            }

            if (c == '\r')
            {
                continue;
            }

            if (c == '\n')
            {
                if (consecutiveNewLines < 2)
                {
                    sb.Append('\n');
                    consecutiveNewLines++;
                }
                previousWasSpace = false;
                continue;
            }

            consecutiveNewLines = 0;

            if (char.IsWhiteSpace(c))
            {
                if (!previousWasSpace)
                {
                    sb.Append(' ');
                    previousWasSpace = true;
                }
                continue;
            }

            sb.Append(c);
            previousWasSpace = false;
        }

        return sb.ToString().Trim();
    }
}
