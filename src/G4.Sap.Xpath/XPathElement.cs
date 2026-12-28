using System.Diagnostics.CodeAnalysis;

using G4.Xpath.Core;

namespace G4.Sap.Xpath;

/// <summary>
/// Represents a located SAP GUI object that can start another search.
/// </summary>
/// <remarks>
/// The identity is a copy, so it stays readable on every thread and after the host releases the live object.
/// A search calls the live object again and must run on the SAP GUI Scripting thread.
/// </remarks>
public sealed class XPathElement : IXPathSearchContext<XPathElement>
{
    #region *** Fields       ***

    // Every search from this element uses the settings and the plan cache of the resolver that located it.
    private readonly XPathResolver _resolver;

    #endregion

    #region *** Constructors ***

    /// <summary>
    /// Copies the identity of a live object and binds it to its resolver.
    /// </summary>
    /// <param name="resolver">The resolver that runs later searches.</param>
    /// <param name="element">The live object, which stays under the control of the host.</param>
    /// <param name="id">The identifier, which was read together with the tree.</param>
    /// <param name="type">The type, which was read together with the tree.</param>
    internal XPathElement(XPathResolver resolver, ISapElement element, string id, string type)
    {
        // Accept the identity as values, because this constructor also runs outside the SAP GUI thread.
        _resolver = resolver;
        Element = element;
        Id = id;
        Type = type;
    }

    #endregion

    #region *** Properties   ***

    /// <summary>
    /// Gets the live object that the host supplied. Use it on the SAP GUI Scripting thread.
    /// </summary>
    public ISapElement Element { get; }

    /// <summary>
    /// Gets the absolute scripting identifier, read while the element was located.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the point where searches start. Only a session entry point starts above its element.
    /// </summary>
    internal string Scope { get; init; } = XPathScopes.Element;

    /// <summary>
    /// Gets the scripting type, read while the element was located.
    /// </summary>
    public string Type { get; }

    #endregion

    #region *** Methods      ***

    /// <inheritdoc />
    /// <remarks>
    /// Elements in the result are <see cref="XPathElement"/> objects.
    /// </remarks>
    public IReadOnlyList<object> Evaluate(string xpath)
    {
        return _resolver.ReadTree(NewQuery(xpath)).Evaluate();
    }

    /// <inheritdoc />
    public XPathElement FindElement(string xpath)
    {
        // Name the locator in the error, because the caller often builds it from data.
        if (TryFindElement(xpath, out var element))
        {
            return element;
        }

        throw new NoSuchElementException($"The XPath '{xpath}' did not match any SAP GUI element.");
    }

    /// <inheritdoc />
    public IReadOnlyList<XPathElement> FindElements(string xpath)
    {
        return _resolver.ReadTree(NewQuery(xpath)).FindElements();
    }

    /// <inheritdoc />
    public string GetExecutionPlan(string xpath)
    {
        return _resolver.GetExecutionPlan(NewQuery(xpath));
    }

    /// <inheritdoc />
    public bool TryFindElement(string xpath, [NotNullWhen(true)] out XPathElement? element)
    {
        // The first match in expression order is the result of a single search.
        var elements = FindElements(xpath);
        element = elements.Count > 0
            ? elements[0]
            : null;

        // The caller decides whether a missing element is an error.
        return element != null;
    }

    // Starts every string search at this element with no extra bindings.
    private XPathQuery NewQuery(string xpath)
    {
        return new XPathQuery
        {
            Element = Element,
            Expression = xpath,
            Scope = Scope
        };
    }

    #endregion
}
