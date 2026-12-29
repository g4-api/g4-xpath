using G4.Xpath.Core;

namespace G4.Xpath.Sap.UnitTests;

[TestClass]
[TestCategory("XPath")]
[TestCategory("UnitTest")]
public sealed class XPathResolverTests
{
    // Shortens the expected identifiers, which all start with the same session.
    private const string UserArea = "/app/con[0]/ses[0]/wnd[0]/usr";

    [TestMethod(DisplayName = "Verify relative steps start at the element.")]
    #region *** Data Set ***
    [DataRow(".", "/cntB")]
    [DataRow("..", "")]
    [DataRow("./..", "")]
    [DataRow("./GuiButton", "/cntB/btnOK,/cntB/btnX")]
    [DataRow("GuiButton[2]", "/cntB/btnX")]
    [DataRow(".//GuiButton[@text='OK']", "/cntB/btnOK")]
    [DataRow("./GuiContainer", null)]
    [DataRow(".//GuiContainer", null)]
    [DataRow("../GuiContainer", "/cntA,/cntB")]
    [DataRow("../GuiContainer[1]/GuiTextField", "/cntA/txtN")]
    [DataRow("..//GuiTextField", "/cntA/txtN,/cntB/txtN")]
    [DataRow("../GuiContainer[contains(@name,'A')]", "/cntA")]
    [DataRow("../*[GuiButton]/GuiTextField", "/cntA/txtN,/cntB/txtN")]
    [DataRow("../../GuiUserArea", "")]
    [DataRow("../../../GuiMainWindow/GuiUserArea", "")]
    [DataRow("../../../../../..", null)]
    [DataRow("../GuiShell | ./GuiTextField", "/cntB/txtN,/shell")]
    [DataRow("../GuiContainer/../GuiShell", "/shell")]
    [DataRow("preceding-sibling::*", "/cntA")]
    [DataRow("following-sibling::*[1]", "/pwdP")]
    [DataRow("ancestor::GuiUserArea", "")]
    [DataRow("parent::*/GuiShell", "/shell")]
    [DataRow("(..)", "")]
    [DataRow("(../GuiShell, .)", "/shell,/cntB")]
    [DataRow("for $x in ../GuiContainer return $x/GuiTextField", "/cntA/txtN,/cntB/txtN")]
    #endregion
    public void FindElementsRelativeTest(string xpath, string? expected)
    {
        // Arrange: a null list means no match. An empty name is the user area itself.
        var identifiers = expected?.Split(',').Select(name => UserArea + name).ToArray() ?? [];
        var container = FindNode(FakeSapElement.NewSession(), name: "/cntB");

        // Act: search with and without the direct strategies.
        var direct = NewResolver(XPathModes.Compatibility, isOptimized: true);
        var engine = NewResolver(XPathModes.Compatibility, isOptimized: false);
        var optimized = direct.GetElement(container).FindElements(xpath);
        var full = engine.GetElement(container).FindElements(xpath);

        // Assert: both give the same elements in the same order.
        Assert.AreSequenceEqual(identifiers, optimized.Select(element => element.Id));
        Assert.AreSequenceEqual(identifiers, full.Select(element => element.Id));
    }

    [TestMethod(DisplayName = "Verify strict mode starts absolute paths at the session.")]
    #region *** Data Set ***
    [DataRow("//GuiTextField", "/cntA/txtN,/cntB/txtN")]
    [DataRow("/GuiSession//GuiShell", "/shell")]
    [DataRow("./GuiTextField", "/cntB/txtN")]
    [DataRow("../GuiContainer[GuiButton/@text = //GuiButton/@text]", "/cntA,/cntB")]
    #endregion
    public void FindElementsStrictTest(string xpath, string expected)
    {
        // Arrange: start at an element, because the modes agree for a session.
        var container = FindNode(FakeSapElement.NewSession(), name: "/cntB");

        // Act: search with and without the direct strategies.
        var direct = NewResolver(XPathModes.Strict, isOptimized: true);
        var engine = NewResolver(XPathModes.Strict, isOptimized: false);
        var optimized = direct.GetElement(container).FindElements(xpath);
        var full = engine.GetElement(container).FindElements(xpath);

        // Assert: the whole session is searched.
        var identifiers = expected.Split(',').Select(name => UserArea + name).ToArray();
        Assert.AreSequenceEqual(identifiers, optimized.Select(element => element.Id));
        Assert.AreSequenceEqual(identifiers, full.Select(element => element.Id));
    }

    [TestMethod(DisplayName = "Verify XPath 3.1 functions work in locators and values.")]
    #region *** Data Set ***
    [DataRow("count(//GuiTextField[matches(@text, '^[0-9]+$')])", "1")]
    [DataRow("count(//GuiButton[lower-case(@text) = 'ok'])", "2")]
    [DataRow("string-join(distinct-values(//GuiButton/@text), '|')", "OK|It's")]
    [DataRow("count(//GuiButton[@text = ('OK', 'Cancel')])", "2")]
    [DataRow("let $x := //GuiTextField[1]/@text return string($x[1])", "12")]
    [DataRow("some $x in //GuiButton satisfies $x/@tooltip = 'Save data'", "True")]
    [DataRow("map{'a': count(//GuiShell)}?a", "1")]
    #endregion
    public void EvaluateTest(string xpath, string expected)
    {
        // Act: evaluate in the whole session.
        var result = new XPathResolver().GetSession(FakeSapElement.NewSession()).Evaluate(xpath);

        // Assert: the sequence has the one expected value.
        Assert.AreEqual(expected, result.Single().ToString());
    }

    [TestMethod(DisplayName = "Verify elements inside maps and arrays become located elements.")]
    public void EvaluateNestedElementsTest()
    {
        // Act: return elements in both kinds of container.
        var session = new XPathResolver().GetSession(FakeSapElement.NewSession());
        var map = (Dictionary<object, object[]>)session.Evaluate("map{'a': //GuiButton}").Single();
        var array = (object[][])session.Evaluate("[//GuiShell, ()]").Single();

        // Assert: member boundaries stay, and every element can start another search.
        Assert.HasCount(4, map.Values.Single());
        Assert.HasCount(2, array);
        Assert.IsEmpty(array[1]);
        Assert.AreEqual($"{UserArea}/shell", ((XPathElement)array[0].Single()).Id);
    }

    [TestMethod(DisplayName = "Verify functions that read resources are blocked in every mode.")]
    #region *** Data Set ***
    [DataRow("doc('file:///C:/Windows/win.ini')")]
    [DataRow("//GuiButton[unparsed-text('file:///C:/x') = 'a']")]
    [DataRow("fn:environment-variable('PATH')")]
    [DataRow("../GuiButton[@text = environment-variable('PATH')]")]
    [DataRow("function-lookup#2")]
    #endregion
    public void ReadTreeBlockedTest(string xpath)
    {
        // Arrange: record the reads of the whole tree.
        var session = FakeSapElement.NewSession();
        var container = FindNode(session, name: "/cntB");
        var direct = new XPathResolver().GetElement(container);
        var engine = NewResolver(XPathModes.Strict, isOptimized: false).GetElement(container);

        // Act and Assert: the policy applies with and without the direct strategies.
        Assert.ThrowsExactly<UnauthorizedAccessException>(() => direct.Evaluate(xpath));
        Assert.ThrowsExactly<UnauthorizedAccessException>(() => engine.Evaluate(xpath));

        // Assert: the expression was rejected before the first call to SAP GUI.
        var reads = session
            .GetTree()
            .Sum(node => node.ChildrenReads + node.PropertyReads.Count);
        Assert.AreEqual(0, reads);
    }

    [TestMethod(DisplayName = "Verify an invalid locator is a selector error.")]
    #region *** Data Set ***
    [DataRow("")]
    [DataRow("//GuiButton[")]
    [DataRow("//GuiButton (: open")]
    [DataRow("//GuiButton[@text='OK]")]
    [DataRow("$missing")]
    [DataRow("//GuiButton/@text")]
    [DataRow("count(//GuiButton)")]
    [DataRow("../GuiButton | //GuiShell")]
    [DataRow("preceding-sibling::*[@name = //GuiButton/@name]")]
    #endregion
    public void FindElementsInvalidTest(string xpath)
    {
        // Arrange: start at an element, where all of these forms are possible.
        var container = FindNode(FakeSapElement.NewSession(), name: "/cntB");

        // Act and Assert: the error has one type, whichever stage finds it.
        Assert.ThrowsExactly<InvalidSelectorException>(
            () => new XPathResolver().GetElement(container).FindElements(xpath)
        );
    }

    [TestMethod(DisplayName = "Verify a missing element is reported or returned as false.")]
    public void FindElementMissingTest()
    {
        // Arrange: search for a type that the tree does not have.
        var session = new XPathResolver().GetSession(FakeSapElement.NewSession());

        // Act: use the optional form.
        var isFound = session.TryFindElement(xpath: "//GuiTree", out var element);

        // Assert: only the required form raises an error, and it names the locator.
        Assert.IsFalse(isFound);
        Assert.IsNull(element);
        var exception = Assert.ThrowsExactly<NoSuchElementException>(() => session.FindElement("//GuiTree"));
        Assert.Contains("//GuiTree", exception.Message);
    }

    [TestMethod(DisplayName = "Verify only the attributes of the locator are read.")]
    #region *** Data Set ***
    [DataRow("//GuiButton[contains(@text, 'O')]", "Text")]
    [DataRow("//GuiButton[@text='OK']", "Text")]
    [DataRow("//GuiButton[last()]", "")]
    [DataRow("//*[contains(@name, 'btn') and @tooltip]", "Name,Tooltip")]
    [DataRow("//*[@*='GridView']", "Changeable,Name,SubType,Text,Tooltip")]
    [DataRow("//GuiContainer[deep-equal(., .)]", "Changeable,Name,SubType,Text,Tooltip")]
    #endregion
    public void ReadTreeAttributesTest(string xpath, string expected)
    {
        // Arrange: the fixture records every property that a search requests.
        var session = FakeSapElement.NewSession();

        // Act: run the search.
        new XPathResolver().GetSession(session).FindElements(xpath);

        // Assert: no other property was requested from any object.
        var reads = session
            .GetTree()
            .SelectMany(node => node.PropertyReads)
            .Distinct()
            .Order(StringComparer.Ordinal);
        Assert.AreEqual(expected, string.Join(',', reads));
    }

    [TestMethod(DisplayName = "Verify the text of a password field is never requested.")]
    public void ReadTreePasswordTest()
    {
        // Arrange: use one resolver for a direct, a full and an identifier search.
        var tree = FakeSapElement.NewSession();
        var session = new XPathResolver().GetSession(tree);
        var password = FindNode(tree, name: "/pwdP");

        // Act: try each way to reach the text.
        var direct = session.FindElements("//GuiPasswordField[@text='SECRET']");
        var full = session.Evaluate("//GuiPasswordField/@*/string()");
        var serialized = session.Evaluate("serialize(//GuiPasswordField)").Single();

        // Assert: the value is absent from the results and was not read.
        Assert.IsEmpty(direct);
        Assert.DoesNotContain("SECRET", full);
        Assert.DoesNotContain("SECRET", (string)serialized);
        Assert.DoesNotContain("Text", password.PropertyReads);
    }

    [TestMethod(DisplayName = "Verify a direct search opens only the branches on its path.")]
    public void ReadTreeBranchesTest()
    {
        // Arrange: collect the work of the search.
        var tree = FakeSapElement.NewSession();
        var resolver = new XPathResolver(new XPathResolverOptions { EnableDiagnostics = true });

        // Act: follow one absolute path, then find one object by its identifier.
        resolver.GetSession(tree).FindElement("/GuiSession/GuiMainWindow/GuiUserArea/GuiContainer[1]/GuiButton[1]");
        var otherReads = FindNode(tree, name: "/cntB").ChildrenReads;
        var lookup = resolver.ReadTree(new XPathQuery
        {
            Element = tree,
            Expression = $"//GuiButton[@id='{UserArea}/cntB/btnOK']",
            Scope = XPathScopes.Document
        });

        // Assert: the second container stayed closed, and the lookup visited the root and the match only.
        Assert.AreEqual(0, otherReads);
        Assert.HasCount(1, lookup.FindElements());
        Assert.AreEqual("Native", lookup.Diagnostics!.Strategy);
        Assert.AreEqual(2, lookup.Diagnostics.VisitedNodes);
    }

    [TestMethod(DisplayName = "Verify the evaluation uses no live object and runs on another thread.")]
    #region *** Data Set ***
    [DataRow("//GuiButton")]
    [DataRow("//GuiButton[matches(@text, 'O')]")]
    [DataRow("..")]
    [DataRow("ancestor::GuiUserArea//GuiButton")]
    #endregion
    public async Task EvaluateReleasedTest(string xpath)
    {
        // Arrange: read the tree, then release every object as a host does after its operation.
        var session = FakeSapElement.NewSession();
        var search = new XPathResolver().ReadTree(new XPathQuery
        {
            Element = FindNode(session, name: "/cntB"),
            Expression = xpath
        });

        // Any later call to the tree raises an error from here on.
        foreach (var node in session.GetTree())
        {
            node.IsReleased = true;
        }

        // Act: evaluate on a thread that does not own the objects.
        var elements = await Task.Run(search.FindElements);

        // Assert: the matches and their identities are available.
        Assert.IsNotEmpty(elements);
        Assert.IsTrue(elements.All(element => element.Id.StartsWith(UserArea) && element.Type.StartsWith("Gui")));
    }

    [TestMethod(DisplayName = "Verify variables and namespaces apply to one search.")]
    public void ReadTreeBindingsTest()
    {
        // Arrange: use the same expression with two values, so the second search reuses the plan.
        var tree = FakeSapElement.NewSession();
        var resolver = new XPathResolver(new XPathResolverOptions { EnableDiagnostics = true });

        // Act: search for two labels.
        var first = ReadTree(value: "OK");
        var second = ReadTree(value: "It's");

        // Assert: the plan is shared and the values are not.
        Assert.IsFalse(first.Diagnostics!.CacheHit);
        Assert.IsTrue(second.Diagnostics!.CacheHit);
        Assert.EndsWith("/btnOK", first.FindElements()[0].Id);
        Assert.EndsWith("/btnX", second.FindElements()[0].Id);

        // Runs the shared expression with one value.
        XPathSearch ReadTree(string value)
        {
            return resolver.ReadTree(new XPathQuery
            {
                Element = tree,
                Expression = "//GuiButton[f:contains(@text, $label)]",
                Namespaces = new Dictionary<string, string> { ["f"] = "http://www.w3.org/2005/xpath-functions" },
                Scope = XPathScopes.Document,
                Variables = new Dictionary<string, object> { ["label"] = value }
            });
        }
    }

    [TestMethod(DisplayName = "Verify a search stops at its limits.")]
    public void ReadTreeLimitsTest()
    {
        // Arrange: allow less than the tree has.
        var session = FakeSapElement.NewSession();
        var nodes = new XPathResolver(new XPathResolverOptions { MaximumNodes = 3 });
        var depth = new XPathResolver(new XPathResolverOptions { MaximumDepth = 1 });
        var timeout = new XPathResolver(new XPathResolverOptions { Timeout = TimeSpan.FromTicks(1) });

        // Act and Assert: each limit has its own error and never returns a partial result.
        Assert.ThrowsExactly<InvalidOperationException>(() => nodes.GetSession(session).FindElements("//GuiButton"));
        Assert.ThrowsExactly<InvalidOperationException>(() => depth.GetSession(session).FindElements("//GuiButton"));
        Assert.ThrowsExactly<TimeoutException>(() => timeout.GetSession(session).FindElements("//GuiButton"));

        // Assert: a cancelled caller stops the search before the first object.
        Assert.ThrowsExactly<OperationCanceledException>(() => new XPathResolver().ReadTree(new XPathQuery
        {
            CancellationToken = new CancellationToken(canceled: true),
            Element = session,
            Expression = "//GuiButton"
        }));
    }

    [TestMethod(DisplayName = "Verify the execution plan names the strategy without a call to SAP GUI.")]
    #region *** Data Set ***
    [DataRow("..", "Native | Parent element | .")]
    [DataRow("//GuiButton[@id='/app/x']", "Native | Identifier lookup | //GuiButton[@id='/app/x']")]
    [DataRow("../GuiButton[2]", "Direct | Simple path | ./GuiButton[2]")]
    [DataRow("//GuiButton[last()]", "Full | General expression | //GuiButton[last()]")]
    #endregion
    public void GetExecutionPlanTest(string xpath, string expected)
    {
        // Arrange: open the element first, because that reads its identity.
        var tree = FindNode(FakeSapElement.NewSession(), name: "/cntB");
        var element = new XPathResolver().GetElement(tree);
        tree.IsReleased = true;

        // Act: describe the locator.
        var plan = element.GetExecutionPlan(xpath);

        // Assert: the text has the strategy, the reason and the normalized expression.
        Assert.AreEqual(expected, plan);
    }

    [TestMethod(DisplayName = "Verify wrong settings are rejected when the resolver is created.")]
    public void NewResolverInvalidTest()
    {
        // Act and Assert: every setting is checked before the first search.
        Assert.ThrowsExactly<ArgumentNullException>(() => new XPathResolver(options: null!));
        Assert.ThrowsExactly<ArgumentException>(
            () => new XPathResolver(new XPathResolverOptions { Mode = "strict" })
        );
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => new XPathResolver(new XPathResolverOptions { MaximumDepth = 0 })
        );
    }

    // Finds one object of the fixture by the end of its identifier.
    private static FakeSapElement FindNode(FakeSapElement session, string name)
    {
        return session.GetTree().Single(node => node.Id.EndsWith(name));
    }

    // Creates a resolver for one mode, with or without the direct strategies.
    private static XPathResolver NewResolver(string mode, bool isOptimized)
    {
        return new XPathResolver(new XPathResolverOptions
        {
            EnableOptimization = isOptimized,
            Mode = mode
        });
    }
}
