namespace G4.Xpath.Swing.UnitTests;

/// <summary>
/// Holds one control in memory, so the tests need no Java application.
/// </summary>
/// <param name="type">The element name.</param>
/// <param name="attributes">The attributes. Every control has an <c>id</c>.</param>
/// <param name="children">The controls inside it.</param>
internal sealed class FakeSwingElement(
    string type,
    Dictionary<string, string> attributes,
    params FakeSwingElement[] children
) : ISwingElement
{
    /// <summary>
    /// Gets the attribute that identifies the control in an assertion.
    /// </summary>
    internal string Id => attributes["id"];

    /// <inheritdoc />
    public string Type { get; } = type;

    /// <summary>
    /// Builds a window with two panels, a table and a second window.
    /// </summary>
    /// <returns>The open windows.</returns>
    internal static FakeSwingElement[] NewWindows()
    {
        return
        [
            New(
                "JFrame",
                "w1",
                "Orders",
                New(
                    "JPanel",
                    "p1",
                    string.Empty,
                    New("JButton", "b1", "Save"),
                    New("JTextField", "t1", "12"),
                    New(
                        "JPanel",
                        "p2",
                        "Inner",
                        New("JButton", "b2", "It's"),
                        New("JButton", "b3", "Save as")
                    )
                ),
                New(
                    "JTable",
                    "g1",
                    string.Empty,
                    New(
                        "Row",
                        "r1",
                        string.Empty,
                        New("Cell", "c1", "1001"),
                        New("Cell", "c2", "Yes")
                    ),
                    New(
                        "Row",
                        "r2",
                        string.Empty,
                        New("Cell", "c3", "1002"),
                        New("Cell", "c4", "No")
                    )
                )
            ),
            New(
                "JDialog",
                "w2",
                "Confirm",
                New("JButton", "b4", "OK")
            )
        ];
    }

    /// <inheritdoc />
    public IEnumerable<KeyValuePair<string, string>> GetAttributes()
    {
        return attributes;
    }

    /// <inheritdoc />
    public IReadOnlyList<ISwingElement> GetChildren()
    {
        return children;
    }

    /// <summary>
    /// Finds a control by its identifier.
    /// </summary>
    /// <param name="windows">The open windows.</param>
    /// <param name="id">The identifier.</param>
    /// <returns>The control.</returns>
    internal static FakeSwingElement FindElement(IEnumerable<FakeSwingElement> windows, string id)
    {
        return GetAll(windows).First(i => i.Id == id);
    }

    // Lists every control in document order.
    private static IEnumerable<FakeSwingElement> GetAll(IEnumerable<FakeSwingElement> elements)
    {
        return elements.SelectMany(i => GetAll(i.GetChildren().Cast<FakeSwingElement>()).Prepend(i));
    }

    // Creates a control. An empty text means that the control has none.
    private static FakeSwingElement New(
        string type,
        string id,
        string text,
        params FakeSwingElement[] children
    )
    {
        var attributes = new Dictionary<string, string> { ["id"] = id, ["enabled"] = "true" };

        if (text.Length > 0)
        {
            attributes["text"] = text;
        }

        return new FakeSwingElement(type, attributes, children);
    }
}
