using System.Xml;

using G4.Xpath.Core.Planning;

namespace G4.Xpath.Sap.Planning;

/// <summary>
/// Describes how to run one expression. A plan holds no live object and no variable value.
/// </summary>
internal sealed record QueryPlan
{
    #region *** Constants    ***

    // Reads single objects by identifier or parent and never lists children.
    internal const string Native = "Native";

    // Follows the steps of a simple path on the live tree.
    internal const string Direct = "Direct";

    // Copies a tree and evaluates the expression with the XPath engine.
    internal const string Full = "Full";

    #endregion

    #region *** Properties   ***

    // Counts the leading parent steps, which run on the live tree before anything else.
    internal int Ancestors { get; init; }

    // Lists the attributes to copy. Other attributes are never read.
    internal IReadOnlySet<string> Attributes { get; init; } = new HashSet<string>();

    // Runs the compiled expression. Null when the plan does not need the XPath engine.
    internal Func<XmlNode, IReadOnlyDictionary<string, object>, object[]>? Evaluate { get; init; }

    // Holds the expression that remains after the leading parent steps.
    internal required string Expression { get; init; }

    // True when the path starts above the root of the tree, so its first step can select the root.
    internal bool IsAbsolute { get; init; }

    // True when the expression can select objects outside the starting element.
    internal bool IsSessionRequired { get; init; }

    // Explains the choice of strategy in diagnostics.
    internal required string Reason { get; init; }

    // Holds the steps of a simple path. Empty when the plan selects the starting element or uses the engine.
    internal IReadOnlyList<PathStep> Steps { get; init; } = [];

    // Names one of the strategies above.
    internal required string Strategy { get; init; }

    #endregion
}
