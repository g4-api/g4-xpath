using G4.Xpath.Core.Planning;

namespace G4.Xpath.Core.UnitTests;

[TestClass]
[TestCategory("XPath")]
[TestCategory("UnitTest")]
public sealed class XPathTokenizerTests
{
    [TestMethod(DisplayName = "Verify every resource function is rejected as a call and as a reference.")]
    #region *** Data Set ***
    [DataRow("doc")]
    [DataRow("doc-available")]
    [DataRow("collection")]
    [DataRow("uri-collection")]
    [DataRow("unparsed-text")]
    [DataRow("unparsed-text-lines")]
    [DataRow("unparsed-text-available")]
    [DataRow("json-doc")]
    [DataRow("environment-variable")]
    [DataRow("available-environment-variables")]
    [DataRow("function-lookup")]
    [DataRow("transform")]
    [DataRow("load-xquery-module")]
    [DataRow("parse-xml")]
    [DataRow("parse-xml-fragment")]
    [DataRow("put")]
    #endregion
    public void AssertFunctionBlockedTest(string name)
    {
        // Act and Assert: a direct call and a named reference are both blocked.
        Assert.ThrowsExactly<UnauthorizedAccessException>(() => AssertExpression($"fn:{name} (: c :) ('x')"));
        Assert.ThrowsExactly<UnauthorizedAccessException>(() => AssertExpression($"apply({name}#1, ['x'])"));

        // Assert: the same name is allowed as an element, an attribute and quoted text.
        AssertExpression($"//{name}[@{name}='{name}(1)']");
    }

    [TestMethod(DisplayName = "Verify quoted text and comments never split into operators.")]
    public void GetTokensLiteralTest()
    {
        // Act: read a literal that contains a bracket and an expression with a nested comment.
        var tokens = XPathTokenizer.GetTokens(
            expression: "//A[@b='x]''(:' (: one (: two :) :) or c]",
            out var spaces
        );

        // Assert: the literal is one token and the comment only separates names.
        string[] expected =
        [
            "//",
            "A",
            "[",
            "@",
            "b",
            "=",
            "'x]''(:'",
            "or",
            "c",
            "]"
        ];

        Assert.AreSequenceEqual(expected, tokens);
        Assert.Contains(7, spaces);
    }

    [TestMethod(DisplayName = "Verify a comment without an end is rejected.")]
    public void GetTokensOpenCommentTest()
    {
        // Act and Assert: the rest of the locator is never dropped silently.
        Assert.ThrowsExactly<FormatException>(() => XPathTokenizer.GetTokens("//A (: open", out _));
    }

    // Applies the resource policy to every token of an expression, as the planners do.
    private static void AssertExpression(string expression)
    {
        // Read the tokens without comments, so a comment cannot hide a call.
        var tokens = XPathTokenizer.GetTokens(expression, out _);

        // Test each token together with the one that follows it.
        for (var index = 0; index < tokens.Count; index++)
        {
            XPathTokenizer.AssertFunction(tokens[index], tokens.ElementAtOrDefault(index + 1));
        }
    }
}
