namespace G4.Xpath.Sap.UnitTests;

/// <summary>
/// Models one SAP GUI object in memory and records what a search reads.
/// </summary>
/// <param name="id">The absolute identifier.</param>
/// <param name="type">The scripting type.</param>
internal sealed class FakeSapElement(string id, string type) : ISapElement
{
    #region *** Properties   ***

    // The children in SAP GUI order.
    internal List<FakeSapElement> Children { get; } = [];

    // Counts the calls that list children, so a test can prove which branches were opened.
    internal int ChildrenReads { get; private set; }

    /// <inheritdoc />
    public string Id { get; } = id;

    // The object that contains this one. Null at the top.
    internal FakeSapElement? Parent { get; private set; }

    // The values by scripting property name. A missing name is a property that the object does not have.
    internal Dictionary<string, string> Properties { get; } = [];

    // The names of the requested properties in order.
    internal List<string> PropertyReads { get; } = [];

    // Fails every later call, as SAP GUI objects do outside their thread or after their release.
    internal bool IsReleased { get; set; }

    /// <inheritdoc />
    public string Type { get; } = type;

    #endregion

    #region *** Methods      ***

    // Builds the application, one connection, and one session with two similar containers.
    // Returns the session. Container B holds text where container A holds a number.
    internal static FakeSapElement NewSession()
    {
        // Add the levels above the session, because identifiers and parents refer to them.
        var application = new FakeSapElement(id: "/app", type: "GuiApplication");
        var connection = application.Add(name: "con[0]", type: "GuiConnection");
        var session = connection.Add(name: "ses[0]", type: "GuiSession");
        session.Properties["Text"] = "SESSION-SECRET";
        var window = session.Add(name: "wnd[0]", type: "GuiMainWindow");
        window.SetProperty("Text", "SAP Easy Access");
        var userArea = window.Add(name: "usr", type: "GuiUserArea");

        // Repeat the same controls, so positions and document order have several matches.
        AddContainer(name: "cntA", number: "12");
        AddContainer(name: "cntB", number: "abc");

        // Add the types that have rules of their own.
        userArea.Add(name: "pwdP", type: "GuiPasswordField").SetProperty("Text", "SECRET");
        userArea
            .Add(name: "shell", type: "GuiShell")
            .SetProperty("SubType", "GridView")
            .SetProperty("Text", string.Empty);

        userArea.Add(name: "odd", type: "Not A Name");
        window.Add(name: "sbar", type: "GuiStatusbar").SetProperty("Text", "Saved");

        // The session is the usual start of a search.
        return session;

        // Adds one container with two buttons and a field.
        // The containers differ only in the text of the field.
        void AddContainer(string name, string number)
        {
            // Give each button another set of attributes, so conditions select one of them.
            var container = userArea.Add(name, type: "GuiContainer");
            container
                .Add(name: "btnOK", type: "GuiButton")
                .SetProperty("Text", "OK")
                .SetProperty("Tooltip", "Save data");

            container
                .Add(name: "btnX", type: "GuiButton")
                .SetProperty("Text", "It's")
                .SetProperty("Changeable", "true");

            container
                .Add(name: "txtN", type: "GuiTextField")
                .SetProperty("Text", number)
                .SetProperty("Changeable", "false");
        }
    }

    /// <inheritdoc />
    public ISapElement? FindById(string id)
    {
        AssertAvailable();

        // Start at the top, because the library passes absolute identifiers only. SAP GUI ignores case.
        var top = this;

        // Each step moves one level toward the application.
        while (top.Parent != null)
        {
            top = top.Parent;
        }

        // The whole tree is searched, also outside the current session.
        return top
            .GetTree()
            .FirstOrDefault(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc />
    public IReadOnlyList<ISapElement> GetChildren()
    {
        AssertAvailable();
        ChildrenReads++;

        // A control without children returns an empty list, as the contract requires.
        return Children;
    }

    /// <inheritdoc />
    public ISapElement? GetParent()
    {
        AssertAvailable();

        // The application has no parent, as in SAP GUI.
        return Parent;
    }

    /// <inheritdoc />
    public string? GetProperty(string name)
    {
        AssertAvailable();
        PropertyReads.Add(name);

        // Null reports a property that the object does not have.
        return Properties.GetValueOrDefault(name);
    }

    // Lists this object and everything below it in document order.
    internal IEnumerable<FakeSapElement> GetTree()
    {
        return Children
            .SelectMany(child => child.GetTree())
            .Prepend(this);
    }

    // Adds a child with an identifier below this one. Returns the child, so the caller can configure it.
    private FakeSapElement Add(string name, string type)
    {
        var child = new FakeSapElement($"{Id}/{name}", type) { Parent = this };
        child.Properties["Name"] = name;
        Children.Add(child);

        // The new object is complete except for its own properties.
        return child;
    }

    // Fails like a COM object that the host released.
    private void AssertAvailable()
    {
        if (IsReleased)
        {
            throw new InvalidOperationException($"The object '{Id}' was used after its release.");
        }
    }

    // Sets one property during the construction of a tree.
    private FakeSapElement SetProperty(string name, string value)
    {
        Properties[name] = value;

        // Return the object, so several properties can follow.
        return this;
    }

    #endregion
}
