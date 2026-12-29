using System.Runtime.InteropServices;

namespace G4.Xpath.Sap.UnitTests;

/// <summary>
/// Acts as a SAP GUI Scripting object for late-bound calls. The member names are those of SAP GUI.
/// </summary>
/// <param name="id">The absolute scripting identifier.</param>
/// <param name="type">The scripting type.</param>
public class FakeSapObject(string id, string type)
{
    // DISP_E_MEMBERNOTFOUND, which SAP GUI returns for a member that the type does not have.
    private const int MemberNotFound = unchecked((int)0x80020003);

    // Holds the direct children in SAP GUI order.
    private readonly List<FakeSapObject> _children = [];

    /// <summary>
    /// Gets the children, or fails like SAP GUI for a type without children.
    /// </summary>
    public FakeCollection Children => IsContainer
        ? new FakeCollection(_children)
        : throw new COMException("Member not found.", MemberNotFound);

    /// <summary>
    /// Gets the absolute scripting identifier.
    /// </summary>
    public string Id { get; } = id;

    /// <summary>
    /// Gets a value that tells whether the type can have children.
    /// </summary>
    public bool IsContainer { get; init; } = true;

    /// <summary>
    /// Gets the technical name of the control.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets the object that contains this one.
    /// </summary>
    public FakeSapObject? Parent { get; private set; }

    /// <summary>
    /// Gets the number of times the button was pressed.
    /// </summary>
    public int Presses { get; private set; }

    /// <summary>
    /// Gets the visible text and counts the read.
    /// </summary>
    public string Text
    {
        get
        {
            // Count the reads, so a test can prove that a password was never requested.
            TextReads++;

            return field;
        }
        init;
    } = string.Empty;

    /// <summary>
    /// Gets the number of times the text was read.
    /// </summary>
    public int TextReads { get; private set; }

    /// <summary>
    /// Gets the scripting type.
    /// </summary>
    public string Type { get; } = type;

    /// <summary>
    /// Adds children and returns this object, so a tree can be written as one expression.
    /// </summary>
    /// <param name="children">The objects to add, in SAP GUI order.</param>
    /// <returns>This object.</returns>
    public FakeSapObject Add(params FakeSapObject[] children)
    {
        // Link both directions, because a search also climbs to the parent.
        foreach (var child in children)
        {
            child.Parent = this;
            _children.Add(child);
        }

        return this;
    }

    /// <summary>
    /// Finds an object at or below this one by its absolute identifier.
    /// </summary>
    /// <param name="id">The absolute identifier.</param>
    /// <param name="raise">True to fail for a missing object. The library always passes false.</param>
    /// <returns>The object, or null.</returns>
    public FakeSapObject? FindById(string id, bool raise)
    {
        // The library must never ask for an error, because a missing object is a normal result.
        if (raise)
        {
            throw new COMException("The control could not be found by id.");
        }

        return Id == id
            ? this
            : _children
                .Select(child => child.FindById(id, raise))
                .FirstOrDefault(match => match != null);
    }

    /// <summary>
    /// Finds a stand-in directly, without the library.
    /// </summary>
    /// <param name="id">The absolute identifier.</param>
    /// <returns>The object.</returns>
    public FakeSapObject Get(string id)
    {
        return FindById(id, raise: false)
            ?? throw new ArgumentException($"The tree has no object '{id}'.", nameof(id));
    }

    /// <summary>
    /// Creates SAP GUI with sessions. Each one has two buttons and a password field.
    /// </summary>
    /// <param name="sessions">The number of sessions.</param>
    /// <returns>The application object.</returns>
    public static FakeSapObject NewApplication(int sessions)
    {
        var connection = new FakeSapObject("/app/con[0]", "GuiConnection");

        // Every session holds the same controls under its own identifier.
        for (var index = 0; index < sessions; index++)
        {
            connection.Add(NewSession($"/app/con[0]/ses[{index}]"));
        }

        return new FakeSapObject("/app", "GuiApplication").Add(connection);
    }

    /// <summary>
    /// Records that the button was pressed.
    /// </summary>
    public void Press()
    {
        Presses++;
    }

    // Creates one session with a window and its controls.
    private static FakeSapObject NewSession(string id)
    {
        var area = $"{id}/wnd[0]/usr";

        return new FakeSapObject(id, "GuiSession")
            .Add(new FakeSapObject($"{id}/wnd[0]", "GuiMainWindow")
                .Add(new FakeSapObject(area, "GuiUserArea")
                    .Add(
                        new FakeSapObject($"{area}/btnSAVE", "GuiButton")
                        {
                            IsContainer = false,
                            Name = "SAVE",
                            Text = "Save"
                        },
                        new FakeSapObject($"{area}/btnEXIT", "GuiButton")
                        {
                            IsContainer = false,
                            Name = "EXIT",
                            Text = "Exit"
                        },
                        new FakeSapObject($"{area}/pwdKEY", "GuiPasswordField")
                        {
                            IsContainer = false,
                            Name = "KEY",
                            Text = "secret"
                        }
                    )));
    }

    /// <summary>
    /// Acts as the collection that SAP GUI returns for children.
    /// </summary>
    /// <param name="items">The items in SAP GUI order.</param>
    public sealed class FakeCollection(IReadOnlyList<FakeSapObject> items)
    {
        /// <summary>
        /// Gets the number of items.
        /// </summary>
        public int Count => items.Count;

        /// <summary>
        /// Gets one item by its position, which starts at zero.
        /// </summary>
        /// <param name="index">The position.</param>
        /// <returns>The item.</returns>
        public FakeSapObject ElementAt(int index)
        {
            return items[index];
        }
    }

    /// <summary>
    /// Acts as the entry that SAP Logon shares in the running object table.
    /// </summary>
    /// <param name="getEngine">Returns the application or fails.</param>
    public sealed class FakeEntry(Func<object?> getEngine)
    {
        /// <summary>
        /// Returns the application, or fails in the way that the test requires.
        /// </summary>
        /// <returns>The application, or null.</returns>
        public object? GetScriptingEngine()
        {
            return getEngine();
        }
    }
}
