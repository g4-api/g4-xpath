using System.Text;

namespace G4.Xpath.Core.Planning;

/// <summary>
/// Answers questions about the text of an expression without evaluating it.
/// </summary>
/// <remarks>
/// The answers only select a strategy. When the text is not clear, an answer chooses the slower strategy, which
/// always gives the correct result.
/// </remarks>
internal sealed class QuerySource
{
    #region *** Constants    ***

    // Functions that read all attributes of an element, although the expression does not name them.
    private static readonly HashSet<string> AttributeFunctions = new(StringComparer.Ordinal)
    {
        "deep-equal",
        "serialize"
    };

    // Axes that can select an object outside the element where they start.
    private static readonly HashSet<string> OutwardAxes = new(StringComparer.Ordinal)
    {
        "ancestor",
        "ancestor-or-self",
        "following",
        "following-sibling",
        "parent",
        "preceding",
        "preceding-sibling"
    };

    #endregion

    #region *** Fields       ***

    // The tokens in source order, with their role in the grammar.
    private readonly IReadOnlyList<Token> _tokens;

    #endregion

    #region *** Constructors ***

    // Rebuilds the text from the tokens, so equal expressions have one spelling.
    private QuerySource(IReadOnlyList<Token> tokens)
    {
        _tokens = tokens;
        Text = ConvertToText(tokens);
    }

    #endregion

    #region *** Properties   ***

    /// <summary>
    /// Gets the expression without comments and extra white space.
    /// </summary>
    internal string Text { get; }

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Reads the text of an expression.
    /// </summary>
    /// <param name="expression">The XPath text.</param>
    /// <returns>The source.</returns>
    /// <exception cref="FormatException">A comment has no end.</exception>
    internal static QuerySource ReadSource(string expression)
    {
        // Use the shared lexical rules, which already hide quoted text and comments.
        var values = XPathTokenizer.GetTokens(expression, out var spaces);
        var tokens = new List<Token>();
        var depth = 0;

        // Join the characters of numbers and parent steps, and find the role of each token.
        for (var index = 0; index < values.Count; index++)
        {
            var isSpaced = spaces.Contains(index);
            var value = values[index];

            // Extend the token while the next character belongs to it and no space separates them.
            while (TestNextJoin(value, index + 1))
            {
                index++;
                value += values[index];
            }

            // A closing bracket belongs to the level outside it.
            if (value is ")" or "]")
            {
                depth--;
            }

            // The same character is a wildcard or an operator, depending on the token before it.
            var isAfterOperand = tokens.Count > 0 && tokens[^1].IsOperand;
            tokens.Add(new Token(
                value,
                isSpaced,
                IsOperand: TestOperand(value, isAfterOperand),
                IsAfterOperand: isAfterOperand,
                depth
            ));

            // An opening bracket starts a new level for the tokens after it.
            if (value is "(" or "[")
            {
                depth++;
            }
        }

        // The tokens now have their final form, so every question can use them.
        return new QuerySource(tokens);

        // Tests whether the value at an index continues the current token.
        // White space always ends a token.
        bool TestNextJoin(string value, int index)
        {
            return index < values.Count
                && !spaces.Contains(index)
                && TestJoin(value, next: values[index]);
        }
    }

    /// <summary>
    /// Rejects every function that reads a resource outside the tree.
    /// </summary>
    /// <exception cref="UnauthorizedAccessException">The expression calls or names a blocked function.</exception>
    internal void AssertFunctions()
    {
        // The shared policy tests each name together with the token after it.
        for (var index = 0; index < _tokens.Count; index++)
        {
            XPathTokenizer.AssertFunction(GetValue(index)!, GetValue(index + 1));
        }
    }

    /// <summary>
    /// Converts a simple path to steps that can run on the live tree.
    /// </summary>
    /// <param name="attributes">The attributes that the live tree can read.</param>
    /// <param name="isAbsolute">True when the path starts above the root of the tree.</param>
    /// <returns>The steps, or null when the expression is not a simple path.</returns>
    /// <remarks>
    /// A simple path has child and descendant steps. Each step has a name or <c>*</c>, and any number of
    /// <c>[n]</c> and <c>[@attribute='value']</c> conditions.
    /// </remarks>
    internal IReadOnlyList<PathStep>? ConvertToSteps(
        IReadOnlySet<string> attributes,
        out bool isAbsolute
    )
    {
        // A leading "." names the starting point, which a relative path has anyway.
        isAbsolute = GetValue(0) is "/" or "//";
        var index = GetValue(0) == "."
            ? 1
            : 0;
        var steps = new List<PathStep>();

        // Read steps until the end. One unknown part makes the whole path general.
        while (index < _tokens.Count)
        {
            // Only the first step of a relative path has no separator.
            var separator = GetValue(index);
            var isSeparator = separator is "/" or "//";
            if (!isSeparator && index > 0)
            {
                return null;
            }

            // Move from the separator to the name behind it.
            if (isSeparator)
            {
                index++;
            }

            // The search compares this name with the type of each object.
            var name = GetValue(index);

            // A name with a prefix, an axis or a function is outside the simple grammar.
            if (name == null || (name != "*" && !TestName(name)))
            {
                return null;
            }

            // Conditions follow the name directly and run from left to right.
            index++;
            var predicates = new List<PathStep.Predicate>();
            while (GetValue(index) == "[")
            {
                var predicate = ReadPredicate(attributes, ref index);

                // One general condition needs the XPath engine for the whole path.
                if (predicate == null)
                {
                    return null;
                }

                predicates.Add(predicate);
            }

            steps.Add(new PathStep(IsDescendant: separator == "//", name, predicates));
        }

        // An expression without a step, such as ".", is not a path.
        return steps.Count == 0
            ? null
            : steps;
    }

    /// <summary>
    /// Lists the attributes that the expression can read.
    /// </summary>
    /// <returns>The attribute names, or null when the expression can read every attribute.</returns>
    internal IReadOnlySet<string>? GetAttributes()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        // Find each attribute step in the short form and in the long form.
        for (var index = 0; index < _tokens.Count; index++)
        {
            // These functions read attributes without a step.
            var value = GetValue(index)!;
            var isFunction = GetValue(index + 1) is "(" or "#";
            if (AttributeFunctions.Contains(value) && isFunction)
            {
                return null;
            }

            // Skip tokens that do not start an attribute step.
            var isLongForm = value == "attribute" && GetValue(index + 1) == "::";
            if (value != "@" && !isLongForm)
            {
                continue;
            }

            // A wildcard, a prefix or a kind test can select every attribute.
            var nameIndex = isLongForm
                ? index + 2
                : index + 1;
            var name = GetValue(nameIndex);
            if (name == null || !TestName(name) || GetValue(nameIndex + 1) is "(" or ":")
            {
                return null;
            }

            names.Add(name);
        }

        // An empty set means that names and structure decide the result.
        return names;
    }

    /// <summary>
    /// Counts the parent steps at the start of a path that otherwise stays below that parent.
    /// </summary>
    /// <returns>The number of steps to climb, or 0 when the expression has another shape.</returns>
    internal int GetLeadingParentCount()
    {
        // A leading "./" does not change the starting point.
        var start = GetLeadingIndex();
        var index = start;
        var count = 0;

        // Read "..", "../..", and so on.
        while (GetValue(index) == "..")
        {
            count++;
            index++;

            // Continue only when another parent step follows the separator.
            if (GetValue(index) == "/" && GetValue(index + 1) == "..")
            {
                index++;
            }
        }

        // The rest must be a path of its own. An operator starts another path from the original element.
        var rest = _tokens.Skip(index).ToArray();
        var isPath = rest.Length == 0 || rest[0].Value is "/" or "//";
        var isSinglePath = rest
            .Where(token => token.Depth == 0)
            .All(token => TestPathToken(token));

        // The rest must also stay below the parent, because nothing else is read.
        var isBelow = !new QuerySource(rest).TestParentAxis()
            && !rest.Skip(1).Any(TestPathStart);

        // Climb only when the whole expression benefits. Otherwise keep it unchanged.
        return isPath && isSinglePath && isBelow
            ? count
            : 0;
    }

    /// <summary>
    /// Removes the parent steps that run on the live tree.
    /// </summary>
    /// <param name="count">The result of <see cref="GetLeadingParentCount"/>.</param>
    /// <returns>The remaining expression, relative to the parent.</returns>
    internal QuerySource SkipParents(int count)
    {
        // Each parent step is one token, with one separator between two of them.
        var length = GetLeadingIndex() + (count * 2) - 1;
        var current = new Token(
            Value: ".",
            IsSpaced: false,
            IsOperand: true,
            IsAfterOperand: false,
            Depth: 0
        );

        // The parent becomes the current element of the rest.
        Token[] tokens =
        [
            current,
            .. _tokens.Skip(length)
        ];

        // A new source keeps this one unchanged for the full plan.
        return new QuerySource(tokens);
    }

    /// <summary>
    /// Tests whether any path starts at the root of the tree.
    /// </summary>
    /// <returns>True for a leading slash or a call to <c>root()</c>.</returns>
    internal bool TestAbsolutePath()
    {
        // Look at every path, including paths inside conditions.
        return _tokens.Any(TestPathStart)
            || _tokens.Where((_, index) => GetValue(index) == "root" && GetValue(index + 1) is "(" or "#").Any();
    }

    /// <summary>
    /// Tests whether a path outside all conditions starts with a step that leaves the current element.
    /// </summary>
    /// <returns>True for paths such as <c>../GuiButton</c> and <c>following-sibling::*</c>.</returns>
    internal bool TestLeavingStep()
    {
        // Check only the first step of each path. Later steps start at an element below the root.
        for (var index = 0; index < _tokens.Count; index++)
        {
            // A condition starts at its own candidate, not at the current element.
            var isInCondition = GetConditionDepth(index) > 0;
            if (isInCondition || !TestOutwardStep(index))
            {
                continue;
            }

            // Ignore "./" before the step, because it does not move.
            var isAfterCurrent = index >= 2
                && GetValue(index - 1) == "/"
                && GetValue(index - 2) == "."
                && !_tokens[index - 2].IsAfterOperand
                && (index < 3 || GetValue(index - 3) is not ("/" or "//"));

            // The first step of a path never follows a separator.
            var isFirst = index == 0 || GetValue(index - 1) is not ("/" or "//");
            if (isFirst || isAfterCurrent)
            {
                return true;
            }
        }

        // No path leaves the element before its first condition.
        return false;
    }

    /// <summary>
    /// Tests whether any step can select a parent, an ancestor or a sibling.
    /// </summary>
    /// <returns>True when a copy of the current element alone is not enough.</returns>
    internal bool TestParentAxis()
    {
        return Enumerable.Range(0, _tokens.Count).Any(TestOutwardStep);
    }

    // Writes the tokens again. A space stays where the source had one, so names never merge.
    private static string ConvertToText(IReadOnlyList<Token> tokens)
    {
        var text = new StringBuilder();

        // A space at the start has no meaning.
        foreach (var token in tokens)
        {
            // Keep a separator between two names.
            if (token.IsSpaced && text.Length > 0)
            {
                text.Append(' ');
            }

            text.Append(token.Value);
        }

        // The compiler and the diagnostics use this text.
        return text.ToString();
    }

    // Counts the open "[" brackets around a token. Parentheses keep the current element, so they do not count.
    private int GetConditionDepth(int index)
    {
        var depth = 0;

        // Read from the start, because a token does not know which kind of bracket encloses it.
        for (var position = 0; position < index; position++)
        {
            depth += GetValue(position) switch
            {
                "[" => 1,
                "]" => -1,
                _ => 0
            };
        }

        // Zero means that the token is outside every condition.
        return depth;
    }

    // Finds the first token after an optional "./".
    private int GetLeadingIndex()
    {
        return GetValue(0) == "." && GetValue(1) == "/"
            ? 2
            : 0;
    }

    // Reads a token, or null after the end, so callers can look ahead without a range check.
    private string? GetValue(int index)
    {
        return index < _tokens.Count
            ? _tokens[index].Value
            : null;
    }

    // Reads one simple condition and moves behind it. Returns null when the condition is general.
    private PathStep.Predicate? ReadPredicate(IReadOnlySet<string> attributes, ref int index)
    {
        // A position must be a whole number from 1. XPath treats other numbers in its own way.
        var value = GetValue(index + 1);
        if (GetValue(index + 2) == "]" && int.TryParse(value, out var position) && position > 0)
        {
            // Continue behind the closing bracket.
            index += 3;

            return new PathStep.Predicate(position, Attribute: string.Empty, Value: string.Empty);
        }

        // An attribute condition has exactly the form [@name='value'].
        var name = GetValue(index + 2);
        var literal = GetValue(index + 4);
        var isEquality = value == "@"
            && name != null
            && attributes.Contains(name)
            && GetValue(index + 3) == "="
            && literal?[0] is '\'' or '"'
            && GetValue(index + 5) == "]";

        // Leave everything else to the XPath engine.
        if (!isEquality)
        {
            return null;
        }

        // A doubled quote inside the literal stands for one quote.
        var quote = literal![..1];
        var text = literal[1..^1].Replace(quote + quote, quote, StringComparison.Ordinal);
        index += 6;

        // The search compares this text with the live value.
        return new PathStep.Predicate(Position: 0, name!, text);
    }

    // Tests whether two neighboring characters form one number or one parent step.
    private static bool TestJoin(string value, string next)
    {
        // Two dots are the parent step.
        if (value == "." && next == ".")
        {
            return true;
        }

        // The tokenizer returns digits one at a time.
        var isNumber = char.IsAsciiDigit(value[0]);
        var isNumberPart = next == "." || (next.Length == 1 && char.IsAsciiDigit(next[0]));

        // A digit or a decimal point continues a number.
        return isNumber && isNumberPart;
    }

    // Tests for a plain name. Quoted text, numbers and symbols start with another character.
    private static bool TestName(string value)
    {
        return (char.IsLetter(value[0]) || value[0] == '_') && !value.EndsWith('}');
    }

    // Tests whether a token ends an operand, so the next name or "*" is an operator.
    private static bool TestOperand(string value, bool isAfterOperand)
    {
        // A name after an operand is a keyword such as "or", "union" or "return".
        if (value == "*" || TestName(value))
        {
            return !isAfterOperand;
        }

        // Quoted text, numbers, closing brackets and current steps are complete operands.
        return value is ")" or "]" or "}" or "." or ".."
            || value[0] is '\'' or '"'
            || char.IsAsciiDigit(value[0]);
    }

    // Tests whether the step at an index can leave the element where it starts.
    private bool TestOutwardStep(int index)
    {
        return GetValue(index) == ".."
            || (OutwardAxes.Contains(GetValue(index)!) && GetValue(index + 1) == "::");
    }

    // Tests for a slash that starts a path instead of separating two steps.
    private static bool TestPathStart(Token token)
    {
        return token.Value is "/" or "//" && !token.IsAfterOperand;
    }

    // Tests whether a token can be part of one path outside its conditions.
    private static bool TestPathToken(Token token)
    {
        // Brackets only enclose conditions here. A name after an operand is an operator.
        return token.Value is "/" or "//" or "::" or "." or "@" or "[" or "]"
            || (token.IsOperand && (token.Value == "*" || TestName(token.Value)));
    }

    #endregion

    #region *** Nested Types ***

    /// <summary>
    /// Holds one token and its role in the grammar.
    /// </summary>
    /// <param name="Value">The text.</param>
    /// <param name="IsSpaced">True when white space or a comment comes before the token.</param>
    /// <param name="IsOperand">True when the token ends an operand.</param>
    /// <param name="IsAfterOperand">True when the previous token ends an operand.</param>
    /// <param name="Depth">The number of open brackets of both kinds around the token.</param>
    private sealed record Token(
        string Value,
        bool IsSpaced,
        bool IsOperand,
        bool IsAfterOperand,
        int Depth
    );

    #endregion
}
