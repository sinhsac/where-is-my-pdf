using System.Text;

namespace WhereIsMyPdf.Core.Services;

/// <summary>
/// Converts free-form user search queries into safe SQLite FTS5 MATCH expressions.
/// Supports quoted phrases ("annual report"), boolean operators (AND, OR, NOT),
/// and automatic prefix matching while safely escaping special punctuation.
/// </summary>
public static class FtsQueryParser
{
    private static readonly HashSet<string> Operators = new(StringComparer.Ordinal)
    {
        "AND", "OR", "NOT"
    };

    public static string BuildFtsQuery(string? rawQuery)
    {
        var tokens = Tokenize(rawQuery);
        if (tokens.Count == 0)
        {
            return string.Empty;
        }

        var output = new List<string>(tokens.Count);
        bool expectOperand = true;

        for (int i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (!token.IsPhrase && Operators.Contains(token.Value))
            {
                // Ignore invalid leading/consecutive/trailing boolean operators
                if (expectOperand || i == tokens.Count - 1)
                {
                    continue;
                }

                // Peek ahead to ensure there is a non-operator operand following
                bool hasNextOperand = false;
                for (int j = i + 1; j < tokens.Count; j++)
                {
                    if (tokens[j].IsPhrase || !Operators.Contains(tokens[j].Value))
                    {
                        hasNextOperand = true;
                        break;
                    }
                }

                if (!hasNextOperand)
                {
                    continue;
                }

                output.Add(token.Value);
                expectOperand = true;
                continue;
            }

            string escaped = EscapeFtsLiteral(token.Value);
            if (string.IsNullOrWhiteSpace(escaped))
            {
                continue;
            }

            // Phrase stays exact; standalone words get prefix wildcard for search-as-you-type
            output.Add(token.IsPhrase ? $"\"{escaped}\"" : $"\"{escaped}\"*");
            expectOperand = false;
        }

        // Strip trailing operator if one slipped in
        while (output.Count > 0 && Operators.Contains(output[^1]))
        {
            output.RemoveAt(output.Count - 1);
        }

        return string.Join(" ", output);
    }

    public static string BuildSafeLiteralQuery(string? rawQuery)
    {
        var tokens = Tokenize(rawQuery);
        var parts = new List<string>(tokens.Count);

        foreach (var token in tokens)
        {
            string escaped = EscapeFtsLiteral(token.Value);
            if (!string.IsNullOrWhiteSpace(escaped))
            {
                parts.Add($"\"{escaped}\"");
            }
        }

        return string.Join(" ", parts);
    }

    public static IReadOnlyList<string> ExtractHighlightTerms(string? rawQuery)
    {
        var tokens = Tokenize(rawQuery);
        var terms = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (!token.IsPhrase && Operators.Contains(token.Value))
            {
                // Skip the negated term right after NOT
                if (token.Value == "NOT" && i + 1 < tokens.Count)
                {
                    i++;
                }
                continue;
            }

            string cleaned = token.Value.Trim();
            if (cleaned.Length > 0 && seen.Add(cleaned))
            {
                terms.Add(cleaned);
            }
        }

        // Sort longer phrases first so multi-word highlights take priority
        terms.Sort((a, b) => b.Length.CompareTo(a.Length));
        return terms;
    }

    private static string EscapeFtsLiteral(string input)
    {
        return input
            .Replace('đ', 'd')
            .Replace('Đ', 'D')
            .Replace("\"", "\"\"")
            .Trim();
    }

    private readonly record struct QueryToken(string Value, bool IsPhrase);

    private static List<QueryToken> Tokenize(string? rawQuery)
    {
        var tokens = new List<QueryToken>();
        if (string.IsNullOrWhiteSpace(rawQuery))
        {
            return tokens;
        }

        var sb = new StringBuilder();
        bool inQuotes = false;

        foreach (char c in rawQuery)
        {
            if (c == '"')
            {
                if (inQuotes)
                {
                    Flush(tokens, sb, isPhrase: true);
                    inQuotes = false;
                }
                else
                {
                    Flush(tokens, sb, isPhrase: false);
                    inQuotes = true;
                }
                continue;
            }

            if (char.IsWhiteSpace(c) && !inQuotes)
            {
                Flush(tokens, sb, isPhrase: false);
                continue;
            }

            sb.Append(c);
        }

        // If a quote was never closed, treat the remainder as normal words rather than breaking FTS5
        if (inQuotes)
        {
            string remainder = sb.ToString();
            sb.Clear();
            foreach (string word in remainder.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                tokens.Add(new QueryToken(word, IsPhrase: false));
            }
        }
        else
        {
            Flush(tokens, sb, isPhrase: false);
        }

        return tokens;
    }

    private static void Flush(List<QueryToken> tokens, StringBuilder sb, bool isPhrase)
    {
        if (sb.Length == 0)
        {
            return;
        }

        string value = sb.ToString().Trim();
        sb.Clear();

        if (value.Length > 0)
        {
            tokens.Add(new QueryToken(value, isPhrase));
        }
    }
}
