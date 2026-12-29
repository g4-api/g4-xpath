namespace G4.Xpath.Swing;

/// <summary>
/// Names the point where a search starts.
/// </summary>
public static class XPathScopes
{
    #region *** Constants    ***

    /// <summary>
    /// Starts above the windows, so <c>//JButton</c> searches every window of the application.
    /// </summary>
    public const string Document = "Document";

    /// <summary>
    /// Starts at one element, so <c>//JButton</c> searches inside it and <c>..</c> selects its parent.
    /// </summary>
    public const string Element = "Element";

    #endregion
}
