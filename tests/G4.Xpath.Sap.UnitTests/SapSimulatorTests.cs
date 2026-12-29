using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using G4.Xpath.Sap.Com;

namespace G4.Xpath.Sap.UnitTests;

[TestClass]
[DoNotParallelize]
[OSCondition(OperatingSystems.Windows)]
[SupportedOSPlatform("windows")]
[TestCategory("XPath")]
[TestCategory("SapSimulator")]
public sealed class SapSimulatorTests
{
    [TestMethod(DisplayName = "Verify a program finds and presses a button without an adapter or a driver.")]
    public void PressButtonTest()
    {
        // Arrange: connect to the logon screen.
        using var simulator = SapSimulator.Start();
        using var gui = SapGui.Attach();
        dynamic statusBar = gui.FindElement("//GuiStatusbar");
        string before = statusBar.Text;

        // Act: press Enter without a user name.
        dynamic enter = gui.FindElement("//GuiButton[@text='Enter']");
        enter.Press();
        string after = statusBar.Text;

        // Assert: SAP GUI reacted to the button.
        Assert.IsEmpty(before);
        Assert.IsNotEmpty(after);
    }

    [TestMethod(DisplayName = "Verify a search starts at a session or a control that the program already has.")]
    public void FromObjectTest()
    {
        // Arrange: take a session and a field, as a program that uses SAP GUI Scripting directly.
        using var simulator = SapSimulator.Start();
        using var gui = SapGui.Attach();
        using var session = SapGui.FromObject(gui.FindElement("/GuiSession"));
        dynamic password = session.FindElement("//GuiPasswordField");
        using var field = SapGui.FromObject((object)password);

        // Act: search from both, with a lookup, a path and the full engine.
        dynamic label = field.FindElement("preceding-sibling::GuiLabel[1]");
        dynamic window = session.FindElement("/GuiSession/GuiMainWindow");
        dynamic lookup = session.FindElement($"//GuiPasswordField[@id='{password.Id}']");
        dynamic user = field.FindElement("../GuiTextField[contains(@name, 'BNAME')]");
        user.Text = "TESTER";
        var text = session.Evaluate("string(//GuiTextField[@text='TESTER']/@text)").Single();

        // Assert: every result is a native object that answers and accepts values.
        Assert.AreEqual("Password", (string)label.Text);
        Assert.AreEqual("GuiMainWindow", (string)window.Type);
        Assert.AreEqual((string)password.Id, (string)lookup.Id);
        Assert.AreEqual("TESTER", text);
    }

    [TestMethod(DisplayName = "Verify a search releases what it read and its result stays usable.")]
    public void ReleaseTest()
    {
        // Arrange: run a search in the way that SapGui does, but keep the list of the objects it reads.
        using var simulator = SapSimulator.Start();
        var gui = SapGui.Attach();
        var session = gui.FindElement("/GuiSession");
        var scope = new ComScope();
        var root = new ComSapElement(session, session, scope);

        // Act: find one button in the whole tree, then release the search and the connection.
        var match = new XPathResolver().GetSession(root).FindElement("//GuiButton[matches(@text, '^Enter$')]");
        object[] sources = [.. scope.Sources];
        dynamic enter = scope.Detach(((ComSapElement)match.Element).Source);
        scope.Dispose();
        gui.Dispose();

        // Assert: many objects were read, and only the result still answers.
        var usable = sources.Where(TestUsable).ToArray();
        Assert.IsGreaterThan(20, sources.Length);
        Assert.HasCount(expected: 1, usable);
        Assert.AreSame((object)enter, usable[0]);
        Assert.AreEqual("Enter", (string)enter.Text);
        Assert.IsTrue(TestUsable(session));
    }

    // Tests whether .NET still holds the COM object. Collections have no type, so any answer counts.
    private static bool TestUsable(object source)
    {
        try
        {
            ComMembers.TryGetProperty(source, name: "Type", out _);

            return true;
        }
        catch (InvalidComObjectException)
        {
            return false;
        }
    }
}
