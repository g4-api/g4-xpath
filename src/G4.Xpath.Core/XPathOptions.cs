namespace G4.Xpath.Core;

/// <summary>
/// Configures the settings that every G4 XPath library shares.
/// </summary>
/// <remarks>
/// Each library derives its own options from this type and adds the settings of its technology.
/// </remarks>
public abstract class XPathOptions
{
    #region *** Properties   ***

    /// <summary>
    /// Selects driver compatible or standard XPath rules with one of the <see cref="XPathModes"/> names.
    /// </summary>
    public string Mode { get; init; } = XPathModes.Compatibility;

    /// <summary>
    /// Allows faster searches that skip reading the whole tree for proven expression shapes.
    /// </summary>
    public bool EnableOptimization { get; init; } = true;

    /// <summary>
    /// Enables collection of detailed timings and counters.
    /// </summary>
    public bool EnableDiagnostics { get; init; }

    /// <summary>
    /// Sets a positive cooperative deadline. Blocking provider calls finish before the next check.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Limits managed visits to a positive number of nodes. Native scans can examine more nodes internally.
    /// </summary>
    public int MaximumNodes { get; init; } = 50000;

    /// <summary>
    /// Sets the deepest permitted level from 1 to 1024. The projection root starts at zero.
    /// </summary>
    public int MaximumDepth { get; init; } = 256;

    /// <summary>
    /// Limits compiled plans per resolver. Zero disables reuse. Live results are never cached.
    /// </summary>
    public int CacheCapacity { get; init; } = 128;

    #endregion
}
