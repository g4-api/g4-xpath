using System.Diagnostics;

using G4.Xpath.Core;

namespace G4.Xpath.Sap.Execution;

/// <summary>
/// Makes every call to SAP GUI for one search and enforces its limits.
/// </summary>
/// <param name="options">The limits, the clock and the counters of the search.</param>
internal sealed class TreeReader(TreeReader.ReaderOptions options)
{
    #region *** Fields       ***

    // The clock already runs, so the compilation counts against the timeout.
    private readonly Stopwatch _clock = options.Clock;

    // Stops the search between two calls. A running SAP GUI call always finishes.
    private readonly CancellationToken _cancellationToken = options.CancellationToken;

    // The limits that the resolver was created with.
    private readonly XPathResolverOptions _limits = options.Limits;

    // Counts visits and reads, also for the node limit.
    private readonly XPathDiagnostics _report = options.Report;

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Reads one attribute of a visited object.
    /// </summary>
    /// <param name="node">The visited object.</param>
    /// <param name="attribute">The attribute name.</param>
    /// <returns>The value, or an empty string when the object does not have the attribute.</returns>
    internal string GetAttribute(SapNode node, string attribute)
    {
        // The type is known already.
        if (attribute == "type")
        {
            return node.Type;
        }

        // The identifier is a member of its own.
        if (attribute == "id")
        {
            _report.PropertyReads++;

            // An empty value stands for an object without an identifier.
            return node.Element.Id ?? string.Empty;
        }

        // Do not call SAP GUI for an attribute that this type never has.
        var property = SapAttributes.GetPropertyName(node.Type, attribute);
        if (property == null)
        {
            return string.Empty;
        }

        // Check the limits here too, because one object can need several calls.
        AssertLimits();
        _report.PropertyReads++;

        // A missing property and an empty one both mean that the attribute is absent.
        return node.Element.GetProperty(property) ?? string.Empty;
    }

    /// <summary>
    /// Reads the children of a visited object once.
    /// </summary>
    /// <param name="node">The visited object.</param>
    /// <returns>The children in SAP GUI order.</returns>
    /// <exception cref="InvalidOperationException">The tree is deeper than the configured limit.</exception>
    internal IReadOnlyList<SapNode> GetChildren(SapNode node)
    {
        // A path can reach the same object several times, so reuse the first answer.
        if (node.Children != null)
        {
            return node.Children;
        }

        // Visit each child, which also reads its type and counts it.
        AssertLimits();
        var children = node.Element
            .GetChildren()
            .Select(NewChild)
            .ToArray();
        node.Children = children;

        // The next step on the same path uses the stored list.
        return children;

        // Visits one child. Its path extends the path of the parent by its position.
        SapNode NewChild(ISapElement child, int index)
        {
            // Keep every level in the path, because the document order depends on it.
            int[] path =
            [
                .. node.Path,
                index
            ];

            // The path gives the child its place in document order.
            return NewNode(child, path);
        }
    }

    /// <summary>
    /// Climbs from an object toward the session.
    /// </summary>
    /// <param name="element">The starting object.</param>
    /// <param name="count">The number of parent steps.</param>
    /// <returns>The object, or null when the climb leaves the session.</returns>
    internal ISapElement? GetAncestor(ISapElement element, int count)
    {
        ISapElement? current = element;

        // Stop at the session, because connections belong to no document.
        for (var step = 0; step < count && current != null; step++)
        {
            current = GetParent(current);
        }

        // Null tells the caller that the path has no result.
        return current;
    }

    /// <summary>
    /// Finds the top of the tree that contains an object.
    /// </summary>
    /// <param name="element">The starting object.</param>
    /// <returns>The session, or the highest parent when there is no session.</returns>
    /// <exception cref="InvalidOperationException">The object is deeper than the configured limit.</exception>
    internal ISapElement GetSession(ISapElement element)
    {
        var current = element;

        // Limit the climb, so a wrong parent link cannot loop forever.
        for (var depth = 0; depth <= _limits.MaximumDepth; depth++)
        {
            var parent = GetParent(current);
            if (parent == null)
            {
                return current;
            }

            current = parent;
        }

        throw new InvalidOperationException("The SAP GUI element is deeper than MaximumDepth.");
    }

    /// <summary>
    /// Records a visit to an object and reads its type.
    /// </summary>
    /// <param name="element">The live object.</param>
    /// <param name="path">The child positions from the root.</param>
    /// <returns>The visited object.</returns>
    /// <exception cref="InvalidOperationException">A node or depth limit is exceeded.</exception>
    internal SapNode NewNode(ISapElement element, int[] path)
    {
        // Count before reading, so the limit stops the next call.
        _report.VisitedNodes++;
        AssertLimits();

        // Report a tree that is too deep instead of returning a part of it. The root has one position.
        if (path.Length - 1 > _limits.MaximumDepth)
        {
            throw new InvalidOperationException("The SAP GUI tree is deeper than MaximumDepth.");
        }

        // Read the type once. Names, attribute rules and results all depend on it.
        return new SapNode(element, element.Type ?? string.Empty, path);
    }

    // Stops the search between two SAP GUI calls when a limit is reached.
    private void AssertLimits()
    {
        // A cancelled caller no longer waits for the result.
        _cancellationToken.ThrowIfCancellationRequested();

        // Report slow calls separately from a large tree.
        if (_clock.Elapsed > _limits.Timeout)
        {
            throw new TimeoutException("Reading the SAP GUI tree exceeded the configured timeout.");
        }

        // A tree this large is usually the result of a locator that starts too high.
        if (_report.VisitedNodes > _limits.MaximumNodes)
        {
            throw new InvalidOperationException("The search visited more than MaximumNodes SAP GUI elements.");
        }
    }

    // Reads the parent of an object. The session has no parent inside its document.
    private ISapElement? GetParent(ISapElement element)
    {
        // The climb can need many calls, so it counts against the timeout.
        AssertLimits();

        // The connection above a session is never part of a search.
        return SapAttributes.TestSession(element.Type)
            ? null
            : element.GetParent();
    }

    #endregion

    #region *** Nested Types ***

    // Carries the parts of one reader, so the constructor has a single argument.
    internal sealed class ReaderOptions
    {
        // Comes from the query of the caller.
        internal required CancellationToken CancellationToken { get; init; }

        // Started before the compilation.
        internal required Stopwatch Clock { get; init; }

        // The settings of the resolver.
        internal required XPathResolverOptions Limits { get; init; }

        // Shared with the search that the caller receives.
        internal required XPathDiagnostics Report { get; init; }
    }

    #endregion
}
