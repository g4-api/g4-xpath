using System.Xml.Linq;
using System.Xml.XPath;

using G4.Xpath.Core;

namespace G4.Xpath.Swing.UnitTests;

[TestClass]
[TestCategory("XPath")]
[TestCategory("UnitTest")]
public sealed class XPathLocatorTests
{
    // One resolver serves all tests, as one serves a driver.
    private static readonly XPathResolver Resolver = new();

    [TestMethod(DisplayName = "Verify that XPath 1.0 locators select the same controls as an XPath 1.0 engine.")]
    #region *** Data Set ***
    [DataRow("/Application")]
    [DataRow("/Application/JFrame")]
    [DataRow("/Application/*")]
    [DataRow("/JFrame")]
    [DataRow("//*")]
    [DataRow("//JButton")]
    [DataRow("//jbutton")]
    [DataRow("//JButton[2]")]
    [DataRow("//JButton[last()]")]
    [DataRow("(//JButton)[2]")]
    [DataRow("(//JButton)[last()]")]
    [DataRow("//JButton[@text='Save']")]
    [DataRow("//JButton[ @text = \"It's\" ]")]
    [DataRow("//JButton[contains(@text,'Save')]")]
    [DataRow("//JButton[starts-with(@text,'Save')][1]")]
    [DataRow("//JButton[not(contains(@text,'Save'))]")]
    [DataRow("//JPanel[not(@text)]")]
    [DataRow("//JTextField[@text>5]")]
    [DataRow("//JTextField[@text=12]")]
    [DataRow("//JTextField[@text+1=13]")]
    [DataRow("//JButton[@enabled=true()]")]
    [DataRow("//JButton[string-length(@text)=2]")]
    [DataRow("//JButton/..")]
    [DataRow("//JButton/parent::JPanel")]
    [DataRow("//JTextField/preceding-sibling::*[1]")]
    [DataRow("//JTextField/following-sibling::JPanel/JButton")]
    [DataRow("//Cell[text()]")]
    [DataRow("//Row[Cell[@text='1002']]/Cell[2]")]
    [DataRow("//Row[Cell/@text='1001']")]
    [DataRow("//JPanel[contains(JButton/@text,'It')]")]
    [DataRow("//JPanel[count(JButton)=2]")]
    [DataRow("//Cell/ancestor::*[2]")]
    [DataRow("//JButton | //Cell")]
    [DataRow("//*[self::Row or self::JTable]")]
    [DataRow("//*[local-name()='JDialog']/JButton")]
    [DataRow("//*[@*='OK']")]
    [DataRow("//*[attribute::text='OK']")]
    [DataRow("//JButton[translate(@text,'SAVE','save')='save']")]
    [DataRow("//JTree")]
    #endregion
    public void FindElementsLegacyLocatorTest(string expression)
    {
        // Evaluate with the engine of .NET, which knows XPath 1.0 only.
        var windows = FakeSwingElement.NewWindows();
        var document = new XDocument(new XElement("Application", windows.Select(ConvertToXml)));
        var expected = document
            .XPathSelectElements(expression)
            .Select(i => i.Attribute("id")?.Value)
            .OfType<string>();

        // Evaluate with the library.
        var actual = Resolver.GetLocator(expression, XPathScopes.Document).FindElements(windows);

        // Both engines agree on the controls and their order.
        Assert.AreEqual(string.Join(' ', expected), ConvertToIds(actual));
    }

    [TestMethod(DisplayName = "Verify that a search from an element follows the scope rules.")]
    #region *** Data Set ***
    [DataRow("p1", "//JPanel", "p2")]
    [DataRow("p1", ".//JButton", "b1 b2 b3")]
    [DataRow("p1", "./JButton", "b1")]
    [DataRow("p1", "JButton", "b1")]
    [DataRow("p1", ".", "p1")]
    [DataRow("p1", "..", "w1")]
    [DataRow("p1", "../JTable", "g1")]
    [DataRow("p1", "following-sibling::*", "g1")]
    [DataRow("p1", "//Cell", "")]
    [DataRow("b1", "../JPanel/JButton[2]", "b3")]
    [DataRow("b3", "ancestor::JFrame//Cell[1]", "c1 c3")]
    [DataRow("r2", "preceding-sibling::Row/Cell", "c1 c2")]
    [DataRow("w1", "..", "")]
    [DataRow("p1", "/JPanel", "")]
    [DataRow("p1", "/JPanel/JButton", "b1")]
    #endregion
    public void FindElementsNestedTest(string id, string expression, string expected)
    {
        // Start at one control of the first window.
        var windows = FakeSwingElement.NewWindows();
        var element = FakeSwingElement.FindElement(windows, id);
        var locator = Resolver.GetLocator(expression, XPathScopes.Element);

        // Pass the windows only when the locator asks for them, as a driver does.
        var actual = locator.FindElements(element, locator.IsTreeRequired ? windows : []);

        // The matches are the original instances in document order.
        Assert.AreEqual(expected, ConvertToIds(actual));
    }

    [TestMethod(DisplayName = "Verify that XPath 3.1 expressions select controls.")]
    #region *** Data Set ***
    [DataRow("//JButton[matches(@text, '^save', 'i')]", "b1 b3")]
    [DataRow("//JButton[lower-case(@text) = 'save']", "b1")]
    [DataRow("//JButton[ends-with(@text, 'as')]", "b3")]
    [DataRow("//JButton[@text = ('OK', 'Save')]", "b1 b4")]
    [DataRow("//Row[some $c in Cell satisfies $c/@text = 'No']", "r2")]
    [DataRow("for $r in //Row return $r/Cell[1]", "c1 c3")]
    [DataRow("//JButton except //JPanel//JButton", "b4")]
    [DataRow("sort(//JPanel/JButton, (), function($b) { string($b/@text) })", "b2 b1 b3")]
    [DataRow("//JTable/Row[number(Cell[1]/@text) = max(//Row/Cell[1]/number(@text))]", "r2")]
    #endregion
    public void FindElementsModernLocatorTest(string expression, string expected)
    {
        // Search every window.
        var actual = Resolver
            .GetLocator(expression, XPathScopes.Document)
            .FindElements(FakeSwingElement.NewWindows());

        // The order is the one the expression asks for.
        Assert.AreEqual(expected, ConvertToIds(actual));
    }

    [TestMethod(DisplayName = "Verify that an invalid locator or one that selects values is refused.")]
    #region *** Data Set ***
    [DataRow("//JButton[")]
    [DataRow("")]
    [DataRow("  ")]
    [DataRow("count(//JButton)")]
    [DataRow("//JButton/@text")]
    [DataRow("//JButton[unknown()]")]
    [DataRow("//JButton (: open")]
    #endregion
    public void FindElementsInvalidLocatorTest(string expression)
    {
        // Syntax fails while compiling and a value fails while searching. The caller sees one exception type.
        Assert.ThrowsExactly<InvalidSelectorException>(() => Resolver
            .GetLocator(expression, XPathScopes.Document)
            .FindElements(FakeSwingElement.NewWindows()));
    }

    [TestMethod(DisplayName = "Verify that functions that read files or the environment are blocked.")]
    #region *** Data Set ***
    [DataRow("doc('file:///c:/a.xml')")]
    [DataRow("//JButton[unparsed-text('file:///c:/a.txt')]")]
    [DataRow("//JButton[environment-variable('PATH')]")]
    #endregion
    public void GetLocatorBlockedFunctionTest(string expression)
    {
        // The policy applies before anything runs.
        Assert.ThrowsExactly<UnauthorizedAccessException>(
            () => Resolver.GetLocator(expression, XPathScopes.Document)
        );
    }

    [TestMethod(DisplayName = "Verify that a locator asks for the application only when it can leave the element.")]
    #region *** Data Set ***
    [DataRow(XPathScopes.Document, "//JButton", true)]
    [DataRow(XPathScopes.Element, "//JButton", false)]
    [DataRow(XPathScopes.Element, ".//JButton[../@text]", true)]
    [DataRow(XPathScopes.Element, "./JButton", false)]
    [DataRow(XPathScopes.Element, "..", true)]
    [DataRow(XPathScopes.Element, "following-sibling::*", true)]
    #endregion
    public void IsTreeRequiredTest(string scope, string expression, bool expected)
    {
        // The answer decides how much a driver reads from the application.
        Assert.AreEqual(expected, Resolver.GetLocator(expression, scope).IsTreeRequired);
    }

    [TestMethod(DisplayName = "Verify that a parent step together with an absolute path is refused.")]
    public void GetLocatorMixedPathsTest()
    {
        // The two paths would start at different documents.
        var exception = Assert.ThrowsExactly<InvalidSelectorException>(
            () => Resolver.GetLocator("../JTable | //JButton", XPathScopes.Element)
        );

        // The message tells the user how to write the locator.
        Assert.Contains("Start every path with '.'", exception.Message);
    }

    [TestMethod(DisplayName = "Verify that wrong arguments are named.")]
    public void FindElementsWrongArgumentTest()
    {
        // Prepare one locator of each scope.
        var windows = FakeSwingElement.NewWindows();
        var document = Resolver.GetLocator("//JButton", XPathScopes.Document);
        var element = Resolver.GetLocator("..", XPathScopes.Element);

        // Each misuse fails instead of returning a wrong result.
        Assert.ThrowsExactly<ArgumentException>(
            () => Resolver.GetLocator("//JButton", scope: "Page")
        );
        Assert.ThrowsExactly<ArgumentException>(
            () => element.FindElements(windows[0], windows: [])
        );
        Assert.ThrowsExactly<InvalidOperationException>(() => element.FindElements(windows));
        Assert.ThrowsExactly<InvalidOperationException>(
            () => document.FindElements(windows[0], windows)
        );
    }

    [TestMethod(DisplayName = "Verify that simultaneous searches with one locator do not mix.")]
    public void FindElementsParallelTest()
    {
        // Every search gets its own tree and the shared compiled locator.
        var results = Enumerable
            .Range(0, 200)
            .AsParallel()
            .Select(_ => Resolver
                .GetLocator("//Row[Cell[matches(@text, '2$')]]", XPathScopes.Document)
                .FindElements(FakeSwingElement.NewWindows()))
            .Select(ConvertToIds)
            .Distinct()
            .ToArray();

        // All searches agree.
        Assert.AreEqual("r2", string.Join('|', results));
    }

    // Joins the identifiers, so one comparison covers the count and the order.
    private static string ConvertToIds(IReadOnlyList<ISwingElement> elements)
    {
        return string.Join(' ', elements.Cast<FakeSwingElement>().Select(i => i.Id));
    }

    // Copies a control for the independent engine.
    private static XElement ConvertToXml(ISwingElement element)
    {
        return new XElement(
            element.Type,
            element.GetAttributes().Select(i => new XAttribute(i.Key, i.Value)),
            element.GetChildren().Select(ConvertToXml)
        );
    }
}
