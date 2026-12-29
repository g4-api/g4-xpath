namespace G4.Xpath.Sap;

/// <summary>
/// Gives the library access to one SAP GUI Scripting object.
/// </summary>
/// <remarks>
/// The host implements this interface over its own SAP GUI Scripting wrapper and keeps ownership of every COM
/// reference. The library calls the members only while it reads the tree, on the thread that started the search.
/// Exceptions from an implementation reach the caller unchanged.
/// </remarks>
public interface ISapElement
{
    #region *** Properties   ***

    /// <summary>
    /// Gets the absolute scripting identifier, such as <c>/app/con[0]/ses[0]/wnd[0]/usr/btnOK</c>.
    /// </summary>
    string Id { get; }

    /// <summary>
    /// Gets the scripting type, such as <c>GuiButton</c>, which becomes the XPath element name.
    /// </summary>
    string Type { get; }

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Finds an object anywhere in SAP GUI by its absolute identifier.
    /// </summary>
    /// <param name="id">The absolute identifier, which starts with <c>/app/</c>.</param>
    /// <returns>The object, or null when no object has that identifier.</returns>
    ISapElement? FindById(string id);

    /// <summary>
    /// Gets the direct children in the order SAP GUI Scripting returns them.
    /// </summary>
    /// <returns>The children, or an empty list when the object is not a container.</returns>
    IReadOnlyList<ISapElement> GetChildren();

    /// <summary>
    /// Gets the object that contains this one.
    /// </summary>
    /// <returns>The parent, or null when there is none.</returns>
    ISapElement? GetParent();

    /// <summary>
    /// Reads one scalar property as text.
    /// </summary>
    /// <param name="name">
    /// The scripting property name: <c>Name</c>, <c>Text</c>, <c>Tooltip</c>, <c>Changeable</c> or <c>SubType</c>.
    /// </param>
    /// <returns>
    /// The value in invariant form, with Booleans as <c>true</c> and <c>false</c>. Null when the object does not
    /// have the property.
    /// </returns>
    /// <remarks>
    /// The library never requests <c>Text</c> from a password field.
    /// </remarks>
    string? GetProperty(string name);

    #endregion
}
