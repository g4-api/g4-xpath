using System.Text.Json;

using G4.Xpath.Core;
using G4.Xpath.Core.Evaluation;
using G4.Xpath.Core.Planning;

namespace G4.Xpath.Sap.Planning;

/// <summary>
/// Selects the cheapest way to run an expression with the same result as a full evaluation.
/// </summary>
/// <remarks>
/// Every call to SAP GUI crosses a process boundary. The planner therefore looks for paths that run without a copy
/// of the tree, limits the copy to the starting element where possible, and lists the attributes to read.
/// </remarks>
/// <param name="options">The settings of the resolver, which stay constant for the life of the cache.</param>
internal sealed class QueryPlanner(XPathResolverOptions options)
{
    #region *** Fields       ***

    // Existing SAP locators were written for XPath 1.0, so compatibility mode keeps its type conversions.
    private readonly SaxonEvaluator _evaluator = new(
        isBackwardsCompatible: options.Mode == XPathModes.Compatibility
    );

    // Compatibility mode keeps absolute paths inside the starting element. Strict mode starts at the session.
    private readonly bool _isCompatible = options.Mode == XPathModes.Compatibility;

    // Off only when a caller wants every expression to run through the XPath engine.
    private readonly bool _isOptimized = options.EnableOptimization;

    // Repeated locators skip the analysis and the compilation.
    private readonly PlanCache<QueryPlan> _plans = new(options.CacheCapacity);

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Returns the plan of a query from the cache, or creates it.
    /// </summary>
    /// <param name="query">The query to analyze.</param>
    /// <param name="isHit">True when an earlier query produced the plan.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="InvalidSelectorException">The expression is invalid.</exception>
    /// <exception cref="ArgumentException">The query is incomplete or its scope is unknown.</exception>
    internal QueryPlan GetPlan(XPathQuery query, out bool isHit)
    {
        // Check the input before it becomes part of a cache key.
        AssertQuery(query);

        // The plan depends on names and scope, never on the live element or the variable values.
        var key = JsonSerializer.Serialize(new
        {
            query.Expression,
            query.Namespaces,
            query.Scope,
            Variables = query.Variables.Keys.Order(StringComparer.Ordinal)
        });

        // Report every kind of invalid text with one exception type.
        try
        {
            return _plans.GetPlan(key, newPlan: () => NewPlan(query), out isHit);
        }
        catch (FormatException e) when (e is not InvalidSelectorException)
        {
            throw new InvalidSelectorException(e.Message, e);
        }

        // Checks the parts that a caller supplies. Reports each one against the query.
        static void AssertQuery(XPathQuery query)
        {
            // Require the query object itself.
            ArgumentNullException.ThrowIfNull(argument: query);

            // An empty locator is a selector error, because it often comes from missing test data.
            if (string.IsNullOrWhiteSpace(query.Expression))
            {
                throw new InvalidSelectorException("The XPath expression is empty.");
            }

            // Report missing objects before the search depends on them.
            if (query.Element == null || query.Namespaces == null || query.Variables == null)
            {
                const string Message = "An element and both binding collections are required.";
                throw new ArgumentException(Message, nameof(query));
            }

            // Refuse unknown names, because the scope changes the meaning of a path.
            if (query.Scope is not (XPathScopes.Document or XPathScopes.Element))
            {
                throw new ArgumentException($"Unknown XPath scope '{query.Scope}'.", nameof(query));
            }
        }
    }

    // Analyzes one expression and compiles it when the XPath engine is needed.
    // Runs once for each distinct query while the cache holds the result.
    private QueryPlan NewPlan(XPathQuery query)
    {
        // Apply the resource policy first, so no strategy can bypass it.
        var source = QuerySource.ReadSource(query.Expression);
        source.AssertFunctions();

        // Only an element has a parent to search. A session is the top of its own document.
        var isElement = query.Scope == XPathScopes.Element;

        // Run leading parent steps on the live tree, so a sibling search does not copy the session.
        var ancestors = isElement && _isOptimized
            ? source.GetLeadingParentCount()
            : 0;

        // The parent becomes the starting point of the remaining path.
        if (ancestors > 0)
        {
            source = source.SkipParents(ancestors);
        }

        // A step that leaves the element conflicts with an absolute path that stays inside it.
        var isAbsolute = source.TestAbsolutePath();
        if (isElement && _isCompatible && isAbsolute && source.TestLeavingStep())
        {
            const string Message = "The expression combines a path from the parent or a sibling of the element with " +
                "an absolute path, which starts at the element. Start every path with '.' or use strict mode.";
            throw new InvalidSelectorException(Message);
        }

        // Copy the whole session only when the expression can leave the element.
        var isStrictPath = !_isCompatible && isAbsolute;
        var isRelativeParent = !isAbsolute && source.TestParentAxis();
        var plan = new QueryPlan
        {
            Ancestors = ancestors,
            Attributes = source.GetAttributes() ?? SapAttributes.Names,
            Expression = source.Text,
            IsAbsolute = !isElement,
            IsSessionRequired = isElement && (isStrictPath || isRelativeParent),
            Reason = "General expression",
            Strategy = QueryPlan.Full
        };

        // A simple path has the same result on the live tree with far fewer calls.
        var directPlan = _isOptimized
            ? NewDirectPlan(plan, source)
            : null;

        // Compile everything else. The engine also reports syntax errors here.
        return directPlan ?? plan with
        {
            Evaluate = _evaluator.NewExpression(
                source.Text,
                query.Namespaces,
                query.Variables.Keys
            )
        };
    }

    // Converts a plan to one that needs no XPath engine. Returns null when the expression is not a simple path.
    private static QueryPlan? NewDirectPlan(QueryPlan plan, QuerySource source)
    {
        // The current element needs no search at all.
        if (source.Text == ".")
        {
            return plan with
            {
                Reason = plan.Ancestors > 0
                    ? "Parent element"
                    : "Current element",
                Strategy = QueryPlan.Native
            };
        }

        // Anything outside the simple grammar keeps the full plan.
        var steps = source.ConvertToSteps(SapAttributes.Names, out var isAbsolute);
        if (steps == null)
        {
            return null;
        }

        // An identifier is unique in SAP GUI, so findById replaces the search.
        var isIdentifier = steps is [{ IsDescendant: true, Predicates: [{ Attribute: "id" }] }];

        // Keep the starting point and add the steps that the live search follows.
        return plan with
        {
            IsAbsolute = plan.IsAbsolute || isAbsolute,
            Reason = isIdentifier
                ? "Identifier lookup"
                : "Simple path",
            Steps = steps,
            Strategy = isIdentifier
                ? QueryPlan.Native
                : QueryPlan.Direct
        };
    }

    #endregion
}
