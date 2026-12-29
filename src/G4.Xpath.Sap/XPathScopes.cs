namespace G4.Xpath.Sap;

/// <summary>
/// Names the point where a search starts.
/// </summary>
public static class XPathScopes
{
    #region *** Constants    ***

    /// <summary>
    /// Starts above the element, as a search in a whole SAP session does. The element is the first step of a path,
    /// so <c>/GuiSession/GuiMainWindow</c> works from a session.
    /// </summary>
    public const string Document = "Document";

    /// <summary>
    /// Starts at the element, so <c>./GuiButton</c> selects its children and <c>..</c> selects its parent.
    /// </summary>
    public const string Element = "Element";

    #endregion
}
