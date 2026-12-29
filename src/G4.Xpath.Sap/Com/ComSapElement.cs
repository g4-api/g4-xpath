using System.Globalization;
using System.Runtime.Versioning;

namespace G4.Xpath.Sap.Com;

/// <summary>
/// Gives the XPath engine access to one SAP GUI Scripting object.
/// </summary>
/// <param name="source">The scripting object.</param>
/// <param name="application">The <c>GuiApplication</c> object, which finds absolute identifiers.</param>
/// <param name="scope">The owner of every object that the search reads.</param>
[SupportedOSPlatform("windows")]
internal sealed class ComSapElement(object source, object application, ComScope scope) : ISapElement
{
    #region *** Constants    ***

    // The type at the top of SAP GUI Scripting. Nothing exists above it.
    internal const string ApplicationType = "GuiApplication";

    #endregion

    #region *** Fields       ***

    // The object that resolves identifiers for this element and for the related ones.
    private readonly object _application = application;

    // Shared by all elements of one search.
    private readonly ComScope _scope = scope;

    // Keeps the identifier after the first call, because it is read several times.
    private string? _id;

    // Keeps the type after the first call, because it is read several times.
    private string? _type;

    #endregion

    #region *** Properties   ***

    /// <inheritdoc />
    public string Id => _id ??= GetProperty(name: "Id") ?? string.Empty;

    /// <summary>
    /// Gets the scripting object, which becomes the result when this element matches.
    /// </summary>
    internal object Source { get; } = source;

    /// <inheritdoc />
    public string Type => _type ??= GetProperty(name: "Type") ?? string.Empty;

    #endregion

    #region *** Methods      ***

    /// <inheritdoc />
    public ISapElement? FindById(string id)
    {
        // The second argument asks SAP GUI to return nothing instead of an error.
        return NewElement(ComMembers.InvokeMethod(_application, "FindById", id, false));
    }

    /// <inheritdoc />
    public IReadOnlyList<ISapElement> GetChildren()
    {
        // Controls such as buttons have no collection. The collection is a COM object too.
        if (!ComMembers.TryGetProperty(Source, name: "Children", out var children))
        {
            return [];
        }

        // Read the items one by one, because every SAP collection supports it.
        _scope.Add(children);
        var count = Convert.ToInt32(
            ComMembers.GetProperty(children, name: "Count"),
            CultureInfo.InvariantCulture
        );
        var elements = new List<ISapElement>(count);
        for (var index = 0; index < count; index++)
        {
            // A control can close while the list is read, so skip an empty place.
            var element = NewElement(ComMembers.InvokeMethod(children, "ElementAt", index));
            if (element != null)
            {
                elements.Add(element);
            }
        }

        // The order is the order of SAP GUI, which positions in locators depend on.
        return elements;
    }

    /// <inheritdoc />
    public ISapElement? GetParent()
    {
        // Stop at the application, because its parent is not part of SAP GUI.
        if (Type == ApplicationType)
        {
            return null;
        }

        // An object without this property is the top of its tree.
        return ComMembers.TryGetProperty(Source, name: "Parent", out var parent)
            ? NewElement(parent)
            : null;
    }

    /// <inheritdoc />
    public string? GetProperty(string name)
    {
        // Null tells the engine that the object does not have the attribute.
        if (!ComMembers.TryGetProperty(Source, name, out var value))
        {
            return null;
        }

        // XPath compares text, so numbers and Booleans must not depend on the culture.
        return value is bool isSet
            ? GetBooleanText(isSet)
            : Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    // Writes a Boolean as XPath does.
    private static string GetBooleanText(bool isSet)
    {
        return isSet
            ? "true"
            : "false";
    }

    // Registers a received object for release and wraps it. Null means that SAP GUI returned no object.
    private ComSapElement? NewElement(object? related)
    {
        return _scope.Add(related) == null
            ? null
            : new ComSapElement(related!, _application, _scope);
    }

    #endregion
}
