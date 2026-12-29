using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using G4.Xpath.Core;

namespace G4.Xpath.Sap.UnitTests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
[SupportedOSPlatform("windows")]
[TestCategory("XPath")]
[TestCategory("UnitTest")]
public sealed class SapGuiTests
{
    // E_ACCESSDENIED, which Windows returns for another user or integrity level.
    private const int AccessDenied = unchecked((int)0x80070005);

    // E_FAIL, which SAP GUI returns when scripting is turned off.
    private const int Failed = unchecked((int)0x80004005);

    // The session that most tests search.
    private const string SessionId = "/app/con[0]/ses[0]";

    // The container of the controls in the practice session.
    private const string UserArea = $"{SessionId}/wnd[0]/usr";

    [TestMethod(DisplayName = "Verify each search strategy returns the native objects of a raw session.")]
    #region *** Data Set ***
    [DataRow("//GuiButton[@id='/app/con[0]/ses[0]/wnd[0]/usr/btnSAVE']", "btnSAVE")]
    [DataRow("/GuiSession/GuiMainWindow/GuiUserArea/GuiButton[2]", "btnEXIT")]
    [DataRow("//GuiButton[@text='Save']", "btnSAVE")]
    [DataRow("//GuiButton[matches(@text, '^(Save|Exit)$')]", "btnSAVE,btnEXIT")]
    [DataRow("//GuiButton[@text='Missing']", null)]
    #endregion
    public void FindElementsTest(string xpath, string? expected)
    {
        // Arrange: a program that holds a session object, as after a call to SAP GUI Scripting.
        var session = FakeSapObject.NewApplication(sessions: 1).Get(SessionId);
        var identifiers = expected?.Split(',').Select(name => $"{UserArea}/{name}").ToArray() ?? [];
        using var gui = SapGui.FromObject(session);

        // Act: search without any adapter.
        FakeSapObject[] elements = [.. gui.FindElements(xpath).Cast<FakeSapObject>()];

        // Assert: the results are the objects themselves.
        Assert.AreSequenceEqual(identifiers, elements.Select(element => element.Id));
        Assert.IsTrue(elements.All(element => element == session.Get(element.Id)));
    }

    [TestMethod(DisplayName = "Verify a located button can be pressed through late binding.")]
    public void FindElementPressTest()
    {
        // Arrange: the only session of a running SAP GUI.
        var application = FakeSapObject.NewApplication(sessions: 1);
        using var gui = NewGui(application, sessionId: null);

        // Act: use the result as a native object.
        dynamic save = gui.FindElement("//GuiButton[@text='Save']");
        save.Press();

        // Assert: only this button was pressed.
        Assert.AreEqual(expected: 1, application.Get($"{UserArea}/btnSAVE").Presses);
        Assert.AreEqual(expected: 0, application.Get($"{UserArea}/btnEXIT").Presses);
    }

    [TestMethod(DisplayName = "Verify a search from a control is relative to it and can leave it.")]
    #region *** Data Set ***
    [DataRow(".", "btnSAVE")]
    [DataRow("../GuiButton[2]", "btnEXIT")]
    [DataRow("following-sibling::GuiButton", "btnEXIT")]
    [DataRow("../GuiButton[@id='/app/con[0]/ses[0]/wnd[0]/usr/btnEXIT']", "btnEXIT")]
    #endregion
    public void FindElementsRelativeTest(string xpath, string expected)
    {
        // Arrange: start at a control that the program already has.
        var save = FakeSapObject.NewApplication(sessions: 1).Get($"{UserArea}/btnSAVE");
        using var gui = SapGui.FromObject(save);

        // Act: search from the control.
        var element = (FakeSapObject)gui.FindElement(xpath);

        // Assert: the path started at the control.
        Assert.AreEqual($"{UserArea}/{expected}", element.Id);
    }

    [TestMethod(DisplayName = "Verify values, maps and arrays contain native objects.")]
    public void EvaluateTest()
    {
        // Arrange: one session with two buttons.
        var application = FakeSapObject.NewApplication(sessions: 1);
        using var gui = NewGui(application, sessionId: null);

        // Act: request a value and two nested results.
        var count = gui.Evaluate("count(//GuiButton)");
        var array = (object[][])gui.Evaluate("[//GuiButton[1], ()]")[0];
        var map = (Dictionary<object, object[]>)gui.Evaluate("map { 'exit': //GuiButton[2] }")[0];

        // Assert: elements are native objects on every level, and an empty member keeps its place.
        Assert.AreEqual(expected: 2, Convert.ToInt32(count[0]));
        Assert.AreSame(application.Get($"{UserArea}/btnSAVE"), array[0][0]);
        Assert.IsEmpty(array[1]);
        Assert.AreSame(application.Get($"{UserArea}/btnEXIT"), map.Single().Value[0]);
    }

    [TestMethod(DisplayName = "Verify a missing element and an invalid locator fail as documented.")]
    public void FindElementFailureTest()
    {
        // Arrange: one session.
        using var gui = NewGui(FakeSapObject.NewApplication(sessions: 1), sessionId: null);

        // Act: search for a missing element without an error first.
        var isFound = gui.TryFindElement("//GuiLabel", out var element);

        // Assert: each failure has its own type.
        Assert.IsFalse(isFound);
        Assert.IsNull(element);
        Assert.ThrowsExactly<NoSuchElementException>(() => gui.FindElement("//GuiLabel"));
        Assert.ThrowsExactly<InvalidSelectorException>(() => gui.FindElements("//GuiLabel["));
        Assert.ThrowsExactly<InvalidSelectorException>(() => gui.FindElements("//GuiButton/@text"));
    }

    [TestMethod(DisplayName = "Verify the text of a password field is never read.")]
    public void PasswordTest()
    {
        // Arrange: a session with a password field.
        var application = FakeSapObject.NewApplication(sessions: 1);
        using var gui = NewGui(application, sessionId: null);

        // Act: ask for the text of every control.
        var values = gui.Evaluate("//@text").Cast<string>().ToArray();

        // Assert: the password is not in the result and was not requested.
        Assert.AreSequenceEqual(["Save", "Exit"], values);
        Assert.AreEqual(expected: 0, application.Get($"{UserArea}/pwdKEY").TextReads);
    }

    [TestMethod(DisplayName = "Verify Attach requires a choice between several sessions and opens the chosen one.")]
    public void AttachSessionTest()
    {
        // Arrange: SAP GUI with two sessions and one without a session.
        var application = FakeSapObject.NewApplication(sessions: 2);
        var empty = FakeSapObject.NewApplication(sessions: 0);

        // Act: attach with and without a choice.
        var several = GetFailure(application, sessionId: null);
        var none = GetFailure(empty, sessionId: null);
        var wrong = GetFailure(application, "/app/con[0]/ses[7]");
        var window = GetFailure(application, $"{SessionId}/wnd[0]");
        using var gui = NewGui(application, "/app/con[0]/ses[1]");
        var button = (FakeSapObject)gui.FindElement("//GuiButton[1]");

        // Assert: the errors name the open sessions, and the search stays in the chosen session.
        Assert.AreEqual(SapGuiErrors.SessionNotSelected, several.Error);
        Assert.Contains("/app/con[0]/ses[0], /app/con[0]/ses[1]", several.Message);
        Assert.AreEqual(SapGuiErrors.SessionNotFound, none.Error);
        Assert.AreEqual(SapGuiErrors.SessionNotFound, wrong.Error);
        Assert.AreEqual(SapGuiErrors.SessionNotFound, window.Error);
        Assert.AreEqual("/app/con[0]/ses[1]/wnd[0]/usr/btnSAVE", button.Id);
    }

    [TestMethod(DisplayName = "Verify every reason for a failed connection has its own error.")]
    public void AttachFailureTest()
    {
        // Arrange: one lookup for each state of SAP GUI.
        var resolver = new XPathResolver();
        var denied = new COMException("Denied", AccessDenied);
        var failed = new COMException("Failed", Failed);
        (Func<string, object?> GetObject, string Error)[] states =
        [
            (_ => null, SapGuiErrors.NotRunning),
            (_ => throw denied, SapGuiErrors.AccessDenied),
            (_ => new FakeSapObject.FakeEntry(() => throw denied), SapGuiErrors.AccessDenied),
            (_ => new FakeSapObject.FakeEntry(() => throw failed), SapGuiErrors.ScriptingDisabled),
            (_ => new FakeSapObject.FakeEntry(() => null), SapGuiErrors.ScriptingDisabled)
        ];

        // Act: attach in every state.
        var errors = states
            .Select(state => Assert.ThrowsExactly<SapGuiException>(
                () => SapGui.Attach(sessionId: null, resolver, state.GetObject)
            ))
            .Select(exception => exception.Error);

        // Assert: a program can tell the states apart.
        Assert.AreSequenceEqual(states.Select(state => state.Error), errors);
    }

    [TestMethod(DisplayName = "Verify other objects are refused and a disposed context cannot search.")]
    public void FromObjectTest()
    {
        // Arrange: a context that is already closed.
        var gui = SapGui.FromObject(FakeSapObject.NewApplication(sessions: 1).Get(SessionId));
        gui.Dispose();

        // Act and assert: both mistakes fail at once instead of returning nothing.
        Assert.ThrowsExactly<ArgumentException>(() => SapGui.FromObject("text"));
        Assert.ThrowsExactly<ArgumentNullException>(() => SapGui.FromObject(null!));
        Assert.ThrowsExactly<ObjectDisposedException>(() => gui.FindElements("//GuiButton"));
    }

    // Connects in a state that must fail and returns the error.
    private static SapGuiException GetFailure(FakeSapObject application, string? sessionId)
    {
        return Assert.ThrowsExactly<SapGuiException>(() => NewGui(application, sessionId));
    }

    // Connects to a practice application in the way that Attach connects to SAP Logon.
    private static SapGui NewGui(FakeSapObject application, string? sessionId)
    {
        return SapGui.Attach(
            sessionId,
            new XPathResolver(),
            getObject: _ => new FakeSapObject.FakeEntry(() => application)
        );
    }
}
