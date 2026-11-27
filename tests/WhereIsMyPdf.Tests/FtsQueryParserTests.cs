using WhereIsMyPdf.Core.Services;
using Xunit;

namespace WhereIsMyPdf.Tests;

public sealed class FtsQueryParserTests
{
    [Fact]
    public void BuildFtsQuery_SimpleWords_AddsPrefixWildcards()
    {
        string q = FtsQueryParser.BuildFtsQuery("invoice 2026");
        Assert.Equal("\"invoice\"* \"2026\"*", q);
    }

    [Fact]
    public void BuildFtsQuery_QuotedPhrase_PreservesExactPhrase()
    {
        string q = FtsQueryParser.BuildFtsQuery("\"annual financial report\" tax");
        Assert.Equal("\"annual financial report\" \"tax\"*", q);
    }

    [Fact]
    public void BuildFtsQuery_BooleanOperators_PreservedSafely()
    {
        string q = FtsQueryParser.BuildFtsQuery("invoice OR receipt NOT draft");
        Assert.Equal("\"invoice\"* OR \"receipt\"* NOT \"draft\"*", q);
    }

    [Fact]
    public void BuildFtsQuery_LeadingAndTrailingOperators_Stripped()
    {
        string q = FtsQueryParser.BuildFtsQuery("OR invoice AND");
        Assert.Equal("\"invoice\"*", q);
    }

    [Fact]
    public void BuildFtsQuery_SpecialCharactersAndUnmatchedQuote_DoesNotBreak()
    {
        string q = FtsQueryParser.BuildFtsQuery("\"C# don't crash");
        Assert.Equal("\"C#\"* \"don't\"* \"crash\"*", q);
    }

    [Fact]
    public void ExtractHighlightTerms_ExcludesNegatedTermsAndOperators()
    {
        var terms = FtsQueryParser.ExtractHighlightTerms("\"tax invoice\" OR receipt NOT draft");
        Assert.Contains("tax invoice", terms);
        Assert.Contains("receipt", terms);
        Assert.DoesNotContain("draft", terms);
        Assert.DoesNotContain("OR", terms);
        Assert.DoesNotContain("NOT", terms);
    }
}
