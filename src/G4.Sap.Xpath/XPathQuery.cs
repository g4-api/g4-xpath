namespace G4.Sap.Xpath;

/// <summary>
/// Carries the starting point and the bindings of one search.
/// </summary>
public sealed class XPathQuery
{
    #region *** Properties   ***

    /// <summary>
    /// Requests cancellation between calls to SAP GUI. A running evaluation finishes first.
    /// </summary>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>
    /// Supplies the live object where the search starts.
    /// </summary>
    public required ISapElement Element { get; init; }

    /// <summary>
    /// Supplies the XPath expression.
    /// </summary>
    public required string Expression { get; init; }

    /// <summary>
    /// Binds XPath prefixes to namespace URIs. Distinct bindings create separate compiled plans.
    /// </summary>
    public IReadOnlyDictionary<string, string> Namespaces { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Selects one of the <see cref="XPathScopes"/> names.
    /// </summary>
    public string Scope { get; init; } = XPathScopes.Element;

    /// <summary>
    /// Binds unprefixed variable names to CLR values. Keep values stable until the evaluation ends.
    /// </summary>
    public IReadOnlyDictionary<string, object> Variables { get; init; } = new Dictionary<string, object>();

    #endregion
}
