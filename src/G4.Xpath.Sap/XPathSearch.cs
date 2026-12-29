using System.Diagnostics;
using System.Xml;

using G4.Xpath.Core;
using G4.Xpath.Sap.Execution;

namespace G4.Xpath.Sap;

/// <summary>
/// Evaluates an expression on a copy of the SAP GUI tree.
/// </summary>
/// <remarks>
/// <see cref="XPathResolver.ReadTree"/> creates a search. The members do not call SAP GUI, so they can run on any
/// thread. The result shows the tree at the time it was read.
/// </remarks>
public sealed class XPathSearch
{
    #region *** Fields       ***

    // The compiled expression. Null when reading the tree already produced the matches.
    private readonly Func<XmlNode, IReadOnlyDictionary<string, object>, object[]>? _evaluate;

    // Located elements keep this resolver for their own searches.
    private readonly XPathResolver _resolver;

    // The copied tree with the live object of each copied element.
    private readonly TreeSnapshot _snapshot;

    // The values of this call. The compiled expression knows only the names.
    private readonly IReadOnlyDictionary<string, object> _variables;

    #endregion

    #region *** Constructors ***

    /// <summary>
    /// Takes ownership of one copied tree.
    /// </summary>
    /// <param name="options">The parts of the search.</param>
    internal XPathSearch(SearchOptions options)
    {
        // Keep the parts only. Evaluation starts when the caller asks for a result.
        _evaluate = options.Evaluate;
        _resolver = options.Resolver;
        _snapshot = options.Snapshot;
        _variables = options.Variables;
        Diagnostics = options.Diagnostics;
    }

    #endregion

    #region *** Properties   ***

    /// <summary>
    /// Gets the counters and timings of this search, or null when the resolver does not collect them.
    /// </summary>
    public XPathDiagnostics? Diagnostics { get; }

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Evaluates the expression and returns elements or values.
    /// </summary>
    /// <returns>
    /// The XPath sequence. Elements are <see cref="XPathElement"/> objects. Attributes are strings.
    /// </returns>
    /// <exception cref="InvalidSelectorException">The evaluation failed, for example on a wrong type.</exception>
    public IReadOnlyList<object> Evaluate()
    {
        // A direct search already holds its matches in document order.
        if (_evaluate == null || _snapshot.Context == null)
        {
            return [.. _snapshot.Matches.Select(NewElement)];
        }

        // Time only the engine, so a slow locator is easy to tell from slow SAP GUI calls.
        var clock = Stopwatch.StartNew();
        var sequence = _evaluate(_snapshot.Context, _variables);
        object[] result = [.. sequence.Select(ConvertResult)];

        // Add this stage to the totals when the resolver collects them.
        if (Diagnostics != null)
        {
            Diagnostics.Evaluation = clock.Elapsed;
            Diagnostics.Total += clock.Elapsed;
        }

        // The caller receives plain values and located elements only.
        return result;
    }

    /// <summary>
    /// Evaluates the expression as a locator.
    /// </summary>
    /// <returns>The matches in expression order, or an empty list.</returns>
    /// <exception cref="InvalidSelectorException">
    /// The evaluation failed, or the expression selected values instead of elements.
    /// </exception>
    public IReadOnlyList<XPathElement> FindElements()
    {
        // Refuse mixed results instead of dropping values without a message.
        var values = Evaluate();

        // One value makes the whole locator invalid.
        if (values.Any(value => value is not XPathElement))
        {
            const string Message = "The locator selected non-elements. Use Evaluate for values.";
            throw new InvalidSelectorException(Message);
        }

        // Every item passed the check, so the order and the count stay the same.
        return [.. values.Cast<XPathElement>()];
    }

    // Replaces copied elements with located ones, including those inside maps and arrays.
    // Other values are already plain CLR objects.
    private object ConvertResult(object value)
    {
        // Test arrays of sequences first, because CLR arrays are covariant.
        return value switch
        {
            XmlElement element => NewElement(_snapshot.Elements[element]),
            object[][] array => array.Select(ConvertSequence).ToArray(),
            Dictionary<object, object[]> map => map.ToDictionary(
                pair => pair.Key,
                pair => ConvertSequence(pair.Value)
            ),
            _ => value
        };
    }

    // Converts one member and keeps its boundary, so an empty member stays in its place.
    private object[] ConvertSequence(object[] sequence)
    {
        return [.. sequence.Select(ConvertResult)];
    }

    // Binds a match to the resolver, so the caller can search from it.
    private XPathElement NewElement(TreeSnapshot.Match match)
    {
        return new XPathElement(
            _resolver,
            match.Element,
            match.Id,
            match.Type
        );
    }

    #endregion

    #region *** Nested Types ***

    // Carries the parts of one search, so the constructor has a single argument.
    internal sealed class SearchOptions
    {
        // Null when the resolver does not collect diagnostics.
        internal required XPathDiagnostics? Diagnostics { get; init; }

        // Null when the plan does not need the XPath engine.
        internal required Func<XmlNode, IReadOnlyDictionary<string, object>, object[]>? Evaluate { get; init; }

        // Runs the later searches of the located elements.
        internal required XPathResolver Resolver { get; init; }

        // Holds the copied tree or the finished matches.
        internal required TreeSnapshot Snapshot { get; init; }

        // Holds the values that the expression reads.
        internal required IReadOnlyDictionary<string, object> Variables { get; init; }
    }

    #endregion
}
