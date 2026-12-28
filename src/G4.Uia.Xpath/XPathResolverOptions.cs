using G4.Xpath.Core;

namespace G4.Uia.Xpath;

/// <summary>
/// Configures execution and resource limits for one resolver instance.
/// </summary>
public sealed class XPathResolverOptions : XPathOptions
{
    #region *** Properties   ***

    /// <summary>
    /// Selects the default navigation policy.
    /// </summary>
    public string TreeView { get; init; } = AutomationTreeViews.DriverDefault;

    /// <summary>
    /// Allows native candidate selection for proven expression shapes.
    /// </summary>
    public bool EnableOptimization { get; init; } = true;

    /// <summary>
    /// Limits UTF-16 characters per text range or combined range collection. Oversize results fail the query.
    /// </summary>
    public int MaximumTextLength { get; init; } = 1_048_576;

    /// <summary>
    /// Bounds the number of entries in a pattern collection before conversion to JSON.
    /// </summary>
    public int MaximumPatternItems { get; init; } = 4096;

    #endregion
}
