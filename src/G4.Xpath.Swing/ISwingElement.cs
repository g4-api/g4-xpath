namespace G4.Xpath.Swing;

/// <summary>
/// Gives a search access to one control, or to one item such as a table cell.
/// </summary>
/// <remarks>
/// The host reads the control tree from the application first and implements this interface over its copy. A search
/// never calls the application, so it can run on any thread.
/// </remarks>
public interface ISwingElement
{
    #region *** Properties   ***

    /// <summary>
    /// Gets the element name, such as <c>JButton</c>. It must be a valid XML name.
    /// </summary>
    string Type { get; }

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Lists the attributes of the control.
    /// </summary>
    /// <returns>The names and values. A name occurs once, and an absent attribute is left out.</returns>
    IEnumerable<KeyValuePair<string, string>> GetAttributes();

    /// <summary>
    /// Lists the controls and items directly inside the control.
    /// </summary>
    /// <returns>The children in the order of the screen tree, or an empty list.</returns>
    IReadOnlyList<ISwingElement> GetChildren();

    #endregion
}
