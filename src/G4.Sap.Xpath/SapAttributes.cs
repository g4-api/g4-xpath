using System.Xml;

namespace G4.Sap.Xpath;

/// <summary>
/// Defines the XPath element name and attributes of a SAP GUI object.
/// </summary>
/// <remarks>
/// The rules match the object model of the SAP Driver Server, so a locator works in both. A session has only its
/// identity, only a shell has <c>subType</c>, and a password field never has <c>text</c>.
/// </remarks>
internal static class SapAttributes
{
    #region *** Constants    ***

    // Names an object whose type is missing or is not a valid XML name.
    private const string FallbackName = "GuiComponent";

    // The type that exposes a password. Its text is never requested.
    private const string PasswordType = "GuiPasswordField";

    // The type that ends the climb to the top of the tree.
    private const string SessionType = "GuiSession";

    // The type that has a more specific kind, such as a grid.
    private const string ShellType = "GuiShell";

    // Lists every attribute. XPath names are case-sensitive.
    internal static readonly IReadOnlySet<string> Names = new HashSet<string>(StringComparer.Ordinal)
    {
        "id",
        "type",
        "name",
        "text",
        "tooltip",
        "changeable",
        "subType"
    };

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Converts a scripting type to an element name.
    /// </summary>
    /// <param name="type">The type of the object.</param>
    /// <returns>The type, or <c>GuiComponent</c> when the type is not a valid name.</returns>
    internal static string ConvertToName(string type)
    {
        // Keep an object with an unexpected type in the tree under a general name.
        try
        {
            return string.IsNullOrWhiteSpace(type)
                ? FallbackName
                : XmlConvert.VerifyNCName(type);
        }
        catch (XmlException)
        {
            return FallbackName;
        }
    }

    /// <summary>
    /// Finds the scripting property behind an attribute.
    /// </summary>
    /// <param name="type">The type of the object.</param>
    /// <param name="attribute">The attribute name, except <c>id</c> and <c>type</c>, which need no property.</param>
    /// <returns>The property to read, or null when objects of this type do not have the attribute.</returns>
    internal static string? GetPropertyName(string type, string attribute)
    {
        // The type decides which properties are safe and useful to read.
        var isSession = TestSession(type);

        // Null means that the object does not have the attribute.
        return attribute switch
        {
            "name" => "Name",
            "text" when !isSession && type != PasswordType => "Text",
            "tooltip" when !isSession => "Tooltip",
            "changeable" when !isSession => "Changeable",
            "subType" when type == ShellType => "SubType",
            _ => null
        };
    }

    /// <summary>
    /// Tests for the object at the top of a search.
    /// </summary>
    /// <param name="type">The type of the object.</param>
    /// <returns>True for a session.</returns>
    internal static bool TestSession(string type)
    {
        return type == SessionType;
    }

    #endregion
}
