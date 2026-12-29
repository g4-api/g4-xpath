using System.Text.Json;
using System.Xml;

using G4.Xpath.Core;
using G4.Xpath.Core.Evaluation;
using G4.Xpath.Core.Planning;

namespace G4.Xpath.Uia.Planning;

/// <summary>
/// Shares compiled XPath across one resolver's contexts without retaining live elements or bound values.
/// </summary>
internal sealed class QueryPlanCache
{
    #region *** Fields       ***

    // Static mode and capacity are fixed for the lifetime of this cache.
    private readonly XPathResolverOptions _options;

    // Share the evaluator's processor while each invocation loads a separate selector.
    private readonly IXPathEvaluator _evaluator;

    // The shared cache owns locking and eviction. This class owns the key and the compilation.
    private readonly PlanCache<CompiledPlan> _plans;

    #endregion

    #region *** Constructors ***

    internal QueryPlanCache(XPathResolverOptions options, IXPathEvaluator evaluator)
    {
        // Keep both dependencies for the cache lifetime because every key assumes the same settings.
        _options = options;
        _evaluator = evaluator;
        _plans = new PlanCache<CompiledPlan>(options.CacheCapacity);
    }

    #endregion

    #region *** Methods      ***

    internal CompiledPlan GetPlan(XPathQuery query, XPathDiagnostics report)
    {
        // The evaluator already reports compiler failures as selector errors.
        try
        {
            return GetCompiledPlan(query, report);
        }
        catch (FormatException e) when (query?.Origin != null && e is not InvalidSelectorException)
        {
            // Native overloads keep their published FormatException for planner failures.
            // The XPath-only search API reports them as selector errors.
            throw new InvalidSelectorException(e.Message, e);
        }
    }

    private CompiledPlan GetCompiledPlan(XPathQuery query, XPathDiagnostics report)
    {
        // Validate the static context before touching the cache or calling the XPath compiler.
        var view = GetValidatedView(query, _options.TreeView);

        // Only bound contexts have a proven document. Arbitrary caller contexts still require validation.
        var isOptimized = _options.EnableOptimization && (query.Context == null || query.Origin != null)
            && view == AutomationTreeViews.DriverDefault;

        // Paths that climb above a window are complete only when the search starts at the desktop.
        var isDesktopRoot = query.Origin?.IsDesktop == true;

        // A compiled expression depends on variable names and namespaces, never on live values.
        var key = JsonSerializer.Serialize(new
        {
            query.Expression,
            isOptimized,
            isDesktopRoot,
            query.Namespaces,
            Names = query.Variables.Keys.Order(StringComparer.Ordinal)
        });

        // Compile only when no equal request came before. Failed plans are never stored.
        var compiled = _plans.GetPlan(
            key,
            newPlan: () =>
            {
                // Only a context-independent predicate can be evaluated against an isolated candidate.
                var isCompatible = _options.Mode == XPathModes.Compatibility;
                var plan = QueryPlanner.NewPlan(
                    query.Expression,
                    isCompatible,
                    isOptimized,
                    isDesktopRoot
                );

                // Attach the evaluators that the selected strategy needs.
                return NewCompiledPlan(plan, query);
            },
            isHit: out var isHit
        );

        // Tell the caller whether this request avoided a compilation.
        report.CacheHit = isHit;

        return compiled;

        // Both plan inspection and execution use this validation before storing any state.
        // Attribute malformed nested values to their owning query so callers can locate the input.
        static string GetValidatedView(XPathQuery query, string defaultView)
        {
            // Reject incomplete requests before dereferencing bindings or constructing a cache key.
            ArgumentNullException.ThrowIfNull(argument: query);

            // Report any missing input against the query that owns it.
            if (query.Root == null || string.IsNullOrWhiteSpace(query.Expression)
                || query.Namespaces == null || query.Variables == null)
            {
                const string Message = "A root, nonempty XPath and both binding collections are required.";
                throw new ArgumentException(Message, nameof(query));
            }

            // Reject unsupported view names instead of silently switching trees.
            var view = query.TreeView ?? defaultView;

            // An unknown name is a configuration error, not a request for the default view.
            if (view is not (AutomationTreeViews.Raw or AutomationTreeViews.Content
                or AutomationTreeViews.Control or AutomationTreeViews.DriverDefault))
            {
                const string Message = "Unknown UI Automation tree view.";
                throw new ArgumentException(Message, nameof(query));
            }

            // The resolved view decides whether native shortcuts are allowed.
            return view;
        }
    }

    private CompiledPlan NewCompiledPlan(QueryPlan plan, XPathQuery query)
    {
        // Only a context-independent predicate can be evaluated against an isolated candidate.
        var isFiltered = plan.Candidate.Groups["filter"].Success;
        var expression = plan.Strategy == "Hybrid" && !plan.Scoped && isFiltered
            ? $"self::*[{plan.Candidate.Groups["filter"].Value}]"
            : plan.Expression;

        // Compile the complete expression even when separate parts replace it, to report every error.
        var evaluate = NewEvaluation(expression);
        var steps = GetStepExpressions(plan)
            .Select(NewEvaluation);

        // The sides of a union are complete plans of their own.
        return new CompiledPlan(
            Plan: plan,
            Evaluate: evaluate,
            Steps: [.. steps],
            Operands: [.. plan.Operands.Select(operand => NewCompiledPlan(operand, query))]
        );

        // Compiles one part of the plan with the static bindings of the query.
        // The variable values are read later, on every call.
        Func<XmlNode, IReadOnlyDictionary<string, object>, object[]> NewEvaluation(string expression)
        {
            return _evaluator.NewExpression(
                expression,
                query.Namespaces,
                query.Variables.Keys
            );
        }

        // Lists the child steps of a route, followed by its tail when no native search covers it.
        // Other strategies have no steps, so the list is empty.
        static IEnumerable<string> GetStepExpressions(QueryPlan plan)
        {
            // Only a route splits the expression.
            if (plan.Route == null)
            {
                return [];
            }

            // Compile every step, so an invalid one fails before any provider access.
            var steps = plan.Route.Steps
                .Concat(plan.Route.After)
                .Select(step => step.Expression);

            // A successful candidate means that a native search replaces the tail.
            return plan.Candidate.Success || plan.Route.Tail.Length == 0
                ? steps
                : steps.Append(plan.Route.Tail);
        }
    }

    #endregion

    #region *** Nested Types ***

    // Pair the immutable syntax plan with a factory for fresh per-call Saxon selectors.
    internal sealed record CompiledPlan(
        QueryPlan Plan,
        Func<XmlNode, IReadOnlyDictionary<string, object>, object[]> Evaluate,
        Func<XmlNode, IReadOnlyDictionary<string, object>, object[]>[] Steps,
        CompiledPlan[] Operands
    );

    #endregion
}
