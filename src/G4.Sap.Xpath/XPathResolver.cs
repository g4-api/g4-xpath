using System.Diagnostics;

using G4.Sap.Xpath.Execution;
using G4.Sap.Xpath.Planning;
using G4.Xpath.Core;

namespace G4.Sap.Xpath;

/// <summary>
/// Searches SAP GUI Scripting trees with XPath 3.1.
/// </summary>
/// <remarks>
/// A resolver holds settings and compiled plans but no live object. Several threads can share it. Every search has
/// two stages. <see cref="ReadTree"/> calls SAP GUI and must run on the thread that owns the scripting objects. The
/// returned <see cref="XPathSearch"/> evaluates a copy and can run on any thread, so a slow expression never blocks
/// SAP GUI. The other members run both stages on the calling thread.
/// </remarks>
public sealed class XPathResolver
{
    #region *** Fields       ***

    // The settings stay constant, because every cached plan depends on them.
    private readonly XPathResolverOptions _options;

    // Plans hold compiled expressions only and are safe to share between searches.
    private readonly QueryPlanner _planner;

    #endregion

    #region *** Constructors ***

    /// <summary>
    /// Starts in compatibility mode with the default limits.
    /// </summary>
    public XPathResolver() : this(new XPathResolverOptions())
    {
    }

    /// <summary>
    /// Applies the same settings to every search of this resolver.
    /// </summary>
    /// <param name="options">The search mode, limits, cache and diagnostic settings.</param>
    /// <exception cref="ArgumentException">The mode is unknown.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A limit is outside its range.</exception>
    public XPathResolver(XPathResolverOptions options)
    {
        // Reject a wrong configuration once, before any search depends on it.
        AssertOptions(options);

        _options = options;
        _planner = new QueryPlanner(options);

        // Checks every setting that a caller can choose. The message names the setting.
        static void AssertOptions(XPathResolverOptions options)
        {
            // Require the options object itself.
            ArgumentNullException.ThrowIfNull(argument: options);

            // Refuse unknown names, because a silent default changes the meaning of locators.
            if (options.Mode is not (XPathModes.Compatibility or XPathModes.Strict))
            {
                var message = $"Unknown XPath mode '{options.Mode}'.";
                throw new ArgumentException(message, nameof(options));
            }

            // A search without a budget can never finish, so every limit must be usable.
            var isTimeoutInvalid = options.Timeout <= TimeSpan.Zero;
            var isDepthInvalid = options.MaximumDepth is < 1 or > 1024;
            var isBudgetInvalid = options.MaximumNodes < 1 || options.CacheCapacity < 0;

            if (isTimeoutInvalid || isDepthInvalid || isBudgetInvalid)
            {
                const string Message = "Timeout and MaximumNodes must be positive, MaximumDepth must be from 1 to " +
                    "1024 and CacheCapacity cannot be negative.";
                throw new ArgumentOutOfRangeException(nameof(options), Message);
            }
        }
    }

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Opens a live object as the start of searches relative to it.
    /// </summary>
    /// <param name="element">A window or control.</param>
    /// <returns>A context where <c>./X</c> selects children and <c>..</c> selects the parent.</returns>
    public XPathElement GetElement(ISapElement element)
    {
        // Require the object before reading its identity.
        ArgumentNullException.ThrowIfNull(argument: element);

        // Read the identity now. Searches start at the object itself.
        return new XPathElement(
            resolver: this,
            element,
            element.Id,
            element.Type
        );
    }

    /// <summary>
    /// Validates a query and describes how it runs, without calling SAP GUI.
    /// </summary>
    /// <param name="query">The expression, scope and bindings to describe.</param>
    /// <returns>The strategy, the reason and the normalized expression.</returns>
    /// <exception cref="InvalidSelectorException">The expression is invalid.</exception>
    public string GetExecutionPlan(XPathQuery query)
    {
        // Compile the expression as a search does, so an invalid locator fails here too.
        var plan = _planner.GetPlan(query, isHit: out _);

        // The three parts have a fixed order, so tests and logs can compare them.
        return $"{plan.Strategy} | {plan.Reason} | {plan.Expression}";
    }

    /// <summary>
    /// Opens a live session as the start of searches in the whole session.
    /// </summary>
    /// <param name="session">The <c>GuiSession</c> object, or another object to search as a document.</param>
    /// <returns>A context where <c>/GuiSession/GuiMainWindow</c> and <c>//GuiButton</c> work.</returns>
    public XPathElement GetSession(ISapElement session)
    {
        // Require the object before reading its identity.
        ArgumentNullException.ThrowIfNull(argument: session);

        // Start above the object, so it can be the first step of a path.
        return new XPathElement(
            resolver: this,
            session,
            session.Id,
            session.Type
        )
        {
            Scope = XPathScopes.Document
        };
    }

    /// <summary>
    /// Reads the part of the live tree that an expression needs.
    /// </summary>
    /// <param name="query">The starting object, the expression and its bindings.</param>
    /// <returns>A search that no longer calls SAP GUI and can be evaluated on any thread.</returns>
    /// <remarks>
    /// Call this method on the thread that owns the SAP GUI Scripting objects. Only the attributes that the
    /// expression uses are read.
    /// </remarks>
    /// <exception cref="InvalidSelectorException">The expression is invalid.</exception>
    /// <exception cref="UnauthorizedAccessException">The expression uses a blocked function.</exception>
    /// <exception cref="TimeoutException">Reading took longer than the configured timeout.</exception>
    /// <exception cref="InvalidOperationException">The tree exceeds the node or depth limit.</exception>
    public XPathSearch ReadTree(XPathQuery query)
    {
        // Compile before the first SAP GUI call, so an invalid locator never reads the tree.
        var clock = Stopwatch.StartNew();
        var plan = _planner.GetPlan(query, out var isHit);
        var report = new XPathDiagnostics
        {
            CacheHit = isHit,
            Compilation = clock.Elapsed,
            Reason = plan.Reason,
            Strategy = plan.Strategy
        };

        // One reader owns the budget of this search. It is discarded with the live references it visited.
        var reader = new TreeReader(new TreeReader.ReaderOptions
        {
            CancellationToken = query.CancellationToken,
            Clock = clock,
            Limits = _options,
            Report = report
        });

        // Read everything now, so the returned search is independent of SAP GUI.
        var snapshot = TreeSearch.ReadSnapshot(reader, plan, query);
        report.Projection = clock.Elapsed - report.Compilation;
        report.Total = clock.Elapsed;

        // Hand over the copy. The caller can release its SAP GUI objects now.
        return new XPathSearch(new XPathSearch.SearchOptions
        {
            Diagnostics = _options.EnableDiagnostics
                ? report
                : null,
            Evaluate = plan.Evaluate,
            Resolver = this,
            Snapshot = snapshot,
            Variables = query.Variables
        });
    }

    #endregion
}
