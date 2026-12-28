using System.Text.RegularExpressions;

namespace G4.Xpath.Core.Planning;

/// <summary>
/// Reads XPath text as tokens, so every library applies the same lexical rules and the same resource policy.
/// </summary>
internal static class XPathTokenizer
{
    #region *** Constants    ***

    // Mask strings and EQName URIs before interpreting names, delimiters or resource calls.
    private static readonly Regex TokenPattern = new(
        """'(?:''|[^'])*'|"(?:""|[^"])*"|Q\{[^{}]*\}|[\p{L}_][\p{L}\p{M}\p{Nd}_.-]*|\(:|:\)|::|//|\s+|.""",
        RegexOptions.Singleline,
        TimeSpan.FromSeconds(2)
    );

    // Deny both direct calls and named references to resource or dynamic lookup functions.
    private static readonly HashSet<string> ExternalFunctions = new(StringComparer.Ordinal)
    {
        "doc",
        "doc-available",
        "collection",
        "uri-collection",
        "unparsed-text",
        "unparsed-text-lines",
        "unparsed-text-available",
        "json-doc",
        "environment-variable",
        "available-environment-variables",
        "function-lookup",
        "transform",
        "load-xquery-module",
        "parse-xml",
        "parse-xml-fragment",
        "put"
    };

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Rejects a function that reads a resource or finds another function by name.
    /// </summary>
    /// <param name="token">The current token.</param>
    /// <param name="next">The token that follows it, or null at the end of the expression.</param>
    /// <exception cref="UnauthorizedAccessException">The tokens call or name a blocked function.</exception>
    internal static void AssertFunction(string token, string? next)
    {
        // A blocked name is harmless as an element or attribute name, so test for a call or a reference.
        if (ExternalFunctions.Contains(token) && next is "(" or "#")
        {
            throw new UnauthorizedAccessException($"Blocked XPath function '{token}'.");
        }
    }

    /// <summary>
    /// Splits text into every lexical token, including white space and comment delimiters.
    /// </summary>
    /// <param name="text">The XPath text.</param>
    /// <returns>The matches in source order, with their positions in the text.</returns>
    internal static Match[] GetRawTokens(string text)
    {
        return [.. TokenPattern.Matches(text).Cast<Match>()];
    }

    /// <summary>
    /// Splits an expression into meaningful tokens and removes its comments and white space.
    /// </summary>
    /// <param name="expression">The XPath text.</param>
    /// <param name="spaces">
    /// The indexes of the tokens that follow white space or a comment, so names and operators stay separate when
    /// the text is written again.
    /// </param>
    /// <returns>The tokens in source order.</returns>
    /// <exception cref="FormatException">A comment has no end.</exception>
    internal static List<string> GetTokens(string expression, out HashSet<int> spaces)
    {
        // XPath comments nest and can contain unmatched quotes. Skip them before lexical analysis.
        var tokens = new List<string>();
        spaces = [];

        // Scan left to right so quotes and comments are recognized in source order.
        for (var offset = 0; offset < expression.Length;)
        {
            // Each match consumes a complete literal, name or delimiter before comment processing.
            var match = TokenPattern.Match(expression, offset);
            offset += match.Length;

            // A comment can contain anything, including quotes and brackets.
            if (match.Value == "(:")
            {
                // Treat a comment as whitespace so adjacent XPath keywords remain separate.
                spaces.Add(tokens.Count);
                var depth = 1;

                // Follow the nesting depth to the matching close delimiter.
                while (depth > 0 && offset < expression.Length)
                {
                    // Nested comments consume two delimiter characters or one ordinary character.
                    var pair = expression.AsSpan(offset);
                    var isOpening = pair.StartsWith("(:");
                    var isClosing = pair.StartsWith(":)");

                    // Move past the characters just read so a delimiter is never counted twice.
                    if (isOpening)
                    {
                        depth++;
                    }
                    else if (isClosing)
                    {
                        depth--;
                    }

                    offset += isOpening || isClosing
                        ? 2
                        : 1;
                }

                // Reject an open comment instead of silently dropping the rest of the locator.
                if (depth != 0)
                {
                    throw new FormatException("Unterminated XPath comment.");
                }
            }
            else if (string.IsNullOrWhiteSpace(match.Value))
            {
                spaces.Add(tokens.Count);
            }
            else
            {
                tokens.Add(match.Value);
            }
        }

        // List positions match the indexes recorded in spaces.
        return tokens;
    }

    #endregion
}
