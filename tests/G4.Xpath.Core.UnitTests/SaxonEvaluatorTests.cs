using System.Xml;

using G4.Xpath.Core.Evaluation;

namespace G4.Xpath.Core.UnitTests;

[TestClass]
[TestCategory("XPath")]
[TestCategory("UnitTest")]
public sealed class SaxonEvaluatorTests
{
    // Holds text that is a number in one field only, so the two type rules give different results.
    private const string Markup = "<Screen><Field text='12' ready='true'/><Field text='abc' ready='true'/></Screen>";

    [TestMethod(DisplayName = "Verify the document itself can be the starting point.")]
    public void EvaluateDocumentContextTest()
    {
        // Arrange: compile a relative path that selects the root element only from the document.
        var tree = new XmlDocument();
        tree.LoadXml(Markup);
        var evaluate = new SaxonEvaluator().NewExpression(
            expression: "Screen",
            namespaces: new Dictionary<string, string>(),
            variables: []
        );

        // Act: start above the root element.
        var result = evaluate(tree, new Dictionary<string, object>());

        // Assert: the original element instance is returned.
        Assert.AreSame(tree.DocumentElement, result.Single());
    }

    [TestMethod(DisplayName = "Verify XPath 1.0 conversions keep locators that compare mixed text.")]
    #region *** Data Set ***
    [DataRow("count(//Field[@text>5])", "1")]
    [DataRow("count(//Field[@text=12])", "1")]
    [DataRow("count(//Field[@ready=true()])", "2")]
    [DataRow("count(//Screen[contains(Field/@text,'12')])", "1")]
    [DataRow("count(//Field[matches(@text,'^[a-z]+$')])", "1")]
    #endregion
    public void EvaluateBackwardsCompatibleTest(string expression, string expected)
    {
        // Act: evaluate with the conversion rules that existing XPath 1.0 locators rely on.
        var result = InvokeExpression(new SaxonEvaluator(isBackwardsCompatible: true), expression);

        // Assert: the locator selects by value and never fails on text that is not a number.
        Assert.AreEqual(expected, result.Single().ToString());
    }

    [TestMethod(DisplayName = "Verify the standard rules report a value that cannot be converted.")]
    public void EvaluateStandardConversionTest()
    {
        // Act and Assert: the evaluation error has the library's type and keeps the original cause.
        var exception = Assert.ThrowsExactly<InvalidSelectorException>(
            action: () => InvokeExpression(new SaxonEvaluator(), expression: "//Field[@text>5]")
        );

        Assert.IsNotNull(exception.InnerException);
    }

    [TestMethod(DisplayName = "Verify an expression that does not compile is a selector error.")]
    #region *** Data Set ***
    [DataRow("//Field[")]
    [DataRow("$missing")]
    [DataRow("p:Field")]
    #endregion
    public void NewExpressionInvalidTest(string expression)
    {
        // Act and Assert: the failure happens at compilation, before any tree is supplied.
        Assert.ThrowsExactly<InvalidSelectorException>(
            action: () => new SaxonEvaluator().NewExpression(
                expression,
                namespaces: new Dictionary<string, string>(),
                variables: []
            )
        );
    }

    [TestMethod(DisplayName = "Verify namespace prefixes and variables are bound for each evaluation.")]
    public void EvaluateBindingsTest()
    {
        // Arrange: compile once with the names only, because the values arrive with each call.
        var tree = new XmlDocument();
        tree.LoadXml(Markup);
        var evaluate = new SaxonEvaluator().NewExpression(
            expression: "count(//Field[fx:contains(@text, $value)])",
            namespaces: new Dictionary<string, string>
            {
                ["fx"] = "http://www.w3.org/2005/xpath-functions"
            },
            variables: ["value"]
        );

        // Act: run the same compiled expression with two values.
        var present = new Dictionary<string, object> { ["value"] = "b" };
        var absent = new Dictionary<string, object> { ["value"] = "x" };
        var matches = evaluate(tree.DocumentElement!, present);
        var misses = evaluate(tree.DocumentElement!, absent);

        // Assert: each call uses its own value.
        Assert.AreEqual("1", matches.Single().ToString());
        Assert.AreEqual("0", misses.Single().ToString());
    }

    // Compiles and runs one expression on the shared markup. Every call uses a new tree.
    private static object[] InvokeExpression(SaxonEvaluator evaluator, string expression)
    {
        // Load the tree first, so a failure always comes from the evaluator.
        var tree = new XmlDocument();
        tree.LoadXml(Markup);

        // Compile without prefixes or variables, which these cases do not use.
        var evaluate = evaluator.NewExpression(
            expression,
            namespaces: new Dictionary<string, string>(),
            variables: []
        );

        // Run once on the root element, because every case starts its search there.
        return evaluate(tree.DocumentElement!, new Dictionary<string, object>());
    }
}
