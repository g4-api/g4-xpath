using System.Xml;

using G4.Xpath.Core.Planning;
using G4.Xpath.Sap.Planning;

namespace G4.Xpath.Sap.Execution;

/// <summary>
/// Runs the part of a plan that needs the live tree.
/// </summary>
internal static class TreeSearch
{
    #region *** Methods      ***

    /// <summary>
    /// Reads the matches of a simple plan, or copies the tree for the XPath engine.
    /// </summary>
    /// <param name="reader">Makes the SAP GUI calls and enforces the limits.</param>
    /// <param name="plan">The plan of the expression.</param>
    /// <param name="query">The starting object and its scope.</param>
    /// <returns>A copy that needs no further SAP GUI call.</returns>
    internal static TreeSnapshot ReadSnapshot(TreeReader reader, QueryPlan plan, XPathQuery query)
    {
        // Run the leading parent steps first. Nothing exists above the session.
        var element = reader.GetAncestor(query.Element, plan.Ancestors);
        if (element == null)
        {
            return new TreeSnapshot();
        }

        // The current element is the result. The point above a session is not an element.
        var isCurrent = plan.Strategy == QueryPlan.Native && plan.Steps.Count == 0;
        if (isCurrent)
        {
            var current = NewMatch(reader, reader.NewNode(element, path: [0]));

            // One match without a copied tree needs no evaluation.
            return new TreeSnapshot
            {
                Matches = plan.IsAbsolute
                    ? []
                    : [current]
            };
        }

        // Start at the session only when the expression can leave the element.
        var top = plan.IsSessionRequired
            ? reader.GetSession(element)
            : element;
        var root = reader.NewNode(top, path: [0]);

        // An identifier needs one call instead of a search.
        if (plan.Strategy == QueryPlan.Native)
        {
            return new TreeSnapshot
            {
                Matches = FindById(reader, plan, root)
            };
        }

        // A simple path visits only the objects on its way.
        if (plan.Strategy == QueryPlan.Direct)
        {
            return new TreeSnapshot
            {
                Matches = [.. FindPath(reader, plan, root).Select(node => NewMatch(reader, node))]
            };
        }

        // Every other expression needs a copy for the XPath engine.
        return NewDocument(reader, plan, query, root, element);
    }

    // Finds the object that a single identifier condition names.
    // The other rules of the step still apply, so the result equals a search.
    private static TreeSnapshot.Match[] FindById(TreeReader reader, QueryPlan plan, SapNode root)
    {
        // The document holds absolute identifiers, so a relative one never matches.
        var step = plan.Steps[0];
        var id = step.Predicates[0].Value;
        var element = id.StartsWith("/app/", StringComparison.Ordinal)
            ? root.Element.FindById(id)
            : null;

        // Nothing has this identifier, so no other rule needs a call.
        if (element == null)
        {
            return [];
        }

        // Read the object as part of the search, so limits and counters include it.
        var node = reader.NewNode(element, path: [0]);
        var match = NewMatch(reader, node);
        var rootId = reader.GetAttribute(root, attribute: "id");

        // The match must be inside the searched tree. Only an absolute path can select its root.
        var isRoot = plan.IsAbsolute && match.Id == rootId;
        var isBelow = match.Id.StartsWith($"{rootId}/", StringComparison.Ordinal);

        // SAP GUI ignores case in identifiers, and XPath does not.
        var isMatch = match.Id == id && (step.Name == "*" || step.Name == node.Name);

        // An identifier belongs to one object, so the result has at most one match.
        return isMatch && (isRoot || isBelow)
            ? [match]
            : [];
    }

    // Follows a simple path level by level. Returns each object once, in document order.
    private static IReadOnlyList<SapNode> FindPath(TreeReader reader, QueryPlan plan, SapNode root)
    {
        // An absolute path starts above the root, so the root itself is the first candidate.
        IReadOnlyList<SapNode> current = [root];
        var isAboveRoot = plan.IsAbsolute;

        // Each step starts at the result of the previous one.
        foreach (var step in plan.Steps)
        {
            // Conditions with a position apply to the children of each parent on its own.
            var groups = isAboveRoot
                ? GetGroups(reader, children: [root], step.IsDescendant)
                : current
                    .Select(reader.GetChildren)
                    .SelectMany(children => GetGroups(reader, children, step.IsDescendant));

            // Nested parents reach the same object twice, so remove repeated ones and restore the order.
            current =
            [
                .. groups
                    .SelectMany(group => SelectNodes(reader, group, step))
                    .Distinct()
                    .OrderBy(node => node.Path, PathComparer.Instance)
            ];
            isAboveRoot = false;
        }

        // The nodes of the last step are the result of the path.
        return current;
    }

    // Returns a list of children, and for a descendant step also the lists below each child.
    private static IEnumerable<IReadOnlyList<SapNode>> GetGroups(
        TreeReader reader,
        IReadOnlyList<SapNode> children,
        bool isDescendant
    )
    {
        yield return children;

        // One level is enough for a child step.
        if (!isDescendant)
        {
            yield break;
        }

        // Go down in document order.
        foreach (var child in children)
        {
            // Each list below the child is a group of its own, because positions restart in it.
            var grandchildren = reader.GetChildren(child);
            foreach (var group in GetGroups(reader, grandchildren, isDescendant))
            {
                yield return group;
            }
        }
    }

    // Copies the tree below a root and finds the node where the evaluation starts.
    // Reads the identifier and the type of each object, and the attributes that the plan lists.
    private static TreeSnapshot NewDocument(
        TreeReader reader,
        QueryPlan plan,
        XPathQuery query,
        SapNode root,
        ISapElement element
    )
    {
        // The copy lives in memory only, so nothing external can be loaded.
        var document = new XmlDocument { XmlResolver = null };
        var elements = new Dictionary<XmlElement, TreeSnapshot.Match>();
        var top = AddElement(document, root);

        // A search in a session starts above it. A search in an element starts at its copy.
        if (query.Scope == XPathScopes.Document)
        {
            return new TreeSnapshot
            {
                Context = document,
                Elements = elements
            };
        }

        // The element is the root of the copy unless the whole session was read.
        var id = plan.IsSessionRequired
            ? element.Id
            : elements[top].Id;
        var context = elements.FirstOrDefault(pair => pair.Value.Id == id).Key;

        // Without a starting point every relative path is wrong, so report it.
        if (context == null)
        {
            var message = $"The SAP GUI element '{id}' is not part of its session tree.";
            throw new InvalidOperationException(message);
        }

        // The evaluation needs only the copy, so SAP GUI is free from here on.
        return new TreeSnapshot
        {
            Context = context,
            Elements = elements
        };

        // Copies one object and everything below it, and remembers its source.
        // Empty attributes are left out, so a test for an attribute means that it has a value.
        XmlElement AddElement(XmlNode parent, SapNode node)
        {
            var copy = document.CreateElement(node.Name);
            var match = NewMatch(reader, node);
            parent.AppendChild(copy);
            elements.Add(copy, match);

            // Use the identity that was read already, and read the other attributes once.
            foreach (var attribute in plan.Attributes.Where(SapAttributes.Names.Contains))
            {
                var value = attribute == "id"
                    ? match.Id
                    : reader.GetAttribute(node, attribute);

                // An absent attribute never matches a condition.
                if (value.Length > 0)
                {
                    copy.SetAttribute(attribute, value);
                }
            }

            // Keep the order of SAP GUI, because positions in locators depend on it.
            foreach (var child in reader.GetChildren(node))
            {
                AddElement(copy, child);
            }

            // The caller needs the copy of the root to find the starting point.
            return copy;
        }
    }

    // Copies the identity of an object while SAP GUI is still available.
    private static TreeSnapshot.Match NewMatch(TreeReader reader, SapNode node)
    {
        // The type was read with the visit, so only the identifier needs a call.
        var id = reader.GetAttribute(node, attribute: "id");

        // The match keeps both values, so reading them later needs no SAP GUI call.
        return new TreeSnapshot.Match(node.Element, id, node.Type);
    }

    // Applies the name and the conditions of a step to the children of one parent.
    private static IReadOnlyList<SapNode> SelectNodes(
        TreeReader reader,
        IReadOnlyList<SapNode> children,
        PathStep step
    )
    {
        // Compare names first, because the types are already known.
        IReadOnlyList<SapNode> nodes = [.. children.Where(node => step.Name == "*" || step.Name == node.Name)];

        // Each condition sees only the result of the previous one.
        foreach (var predicate in step.Predicates)
        {
            nodes = predicate.Position > 0
                ? [.. nodes.Skip(predicate.Position - 1).Take(1)]
                : [.. nodes.Where(node => TestAttribute(reader, node, predicate))];
        }

        // The remaining nodes meet all conditions.
        return nodes;
    }

    // Tests an attribute condition. An empty value means that the attribute is absent, so it never matches.
    private static bool TestAttribute(TreeReader reader, SapNode node, PathStep.Predicate predicate)
    {
        // Read the attribute only for nodes that met every earlier condition.
        var value = reader.GetAttribute(node, predicate.Attribute);

        // XPath compares text exactly, including case.
        return value.Length > 0 && value == predicate.Value;
    }

    #endregion

    #region *** Nested Types ***

    // Orders objects by their child positions, with each parent before its children.
    private sealed class PathComparer : IComparer<int[]>
    {
        #region *** Constants    ***

        // The comparer has no state, so one instance serves every search.
        internal static readonly PathComparer Instance = new();

        #endregion

        #region *** Methods      ***

        /// <inheritdoc />
        public int Compare(int[]? x, int[]? y)
        {
            return x.AsSpan().SequenceCompareTo(y);
        }

        #endregion
    }

    #endregion
}
