using System.Xml;

using G4.Xpath.Core;

namespace G4.Xpath.Swing;

/// <summary>
/// Finds controls with one compiled XPath expression.
/// </summary>
/// <remarks>
/// A locator holds no control, so several threads can use it at the same time.
/// </remarks>
public sealed class XPathLocator
{
    #region *** Constants    ***

    // The element around all windows. It stands for the application and is never a match.
    private const string RootName = "Application";

    #endregion

    #region *** Fields       ***

    // The attributes the expression can read, or null for all. Copying no others keeps large trees fast.
    private readonly IReadOnlySet<string>? _attributes;

    // The compiled expression.
    private readonly Func<XmlNode, IReadOnlyDictionary<string, object>, object[]> _evaluate;

    #endregion

    #region *** Constructors ***

    // Only the resolver creates locators, because it checks the expression first.
    internal XPathLocator(
        Func<XmlNode, IReadOnlyDictionary<string, object>, object[]> evaluate,
        IReadOnlySet<string>? attributes
    )
    {
        _attributes = attributes;
        _evaluate = evaluate;
    }

    #endregion

    #region *** Properties   ***

    /// <summary>
    /// Gets a value indicating whether a search needs every window of the application.
    /// </summary>
    /// <remarks>
    /// False when the search starts at an element and stays inside it. The host then reads that element only.
    /// </remarks>
    public bool IsTreeRequired { get; internal init; }

    // True when a path starts with a slash. Inside an element, such a path never selects the element itself.
    internal bool IsAbsolute { get; init; }

    // True when the search starts at an element.
    internal bool IsElement { get; init; }

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Searches the whole application.
    /// </summary>
    /// <param name="windows">The open windows with everything inside them.</param>
    /// <returns>The matches in document order; empty when none matches.</returns>
    /// <exception cref="InvalidOperationException">The locator starts at an element.</exception>
    /// <exception cref="InvalidSelectorException">The expression selects values instead of elements.</exception>
    public IReadOnlyList<ISwingElement> FindElements(IReadOnlyList<ISwingElement> windows)
    {
        ArgumentNullException.ThrowIfNull(argument: windows);

        // Without its element the locator has no starting point.
        if (IsElement)
        {
            throw new InvalidOperationException("The locator starts at an element. Pass the element.");
        }

        // Start above the windows, so a path can name the application first.
        var tree = new ElementTree(_attributes);
        tree.AddApplication(windows);

        return ConvertToElements(tree, context: tree.Document);
    }

    /// <summary>
    /// Searches from one element.
    /// </summary>
    /// <param name="element">The element where the search starts.</param>
    /// <param name="windows">
    /// The open windows when <see cref="IsTreeRequired"/> is true. They must contain the same
    /// <paramref name="element"/> instance. Otherwise the list is not read and can be empty.
    /// </param>
    /// <returns>The matches in document order; empty when none matches.</returns>
    /// <exception cref="ArgumentException">The windows do not contain the element.</exception>
    /// <exception cref="InvalidOperationException">The locator searches the whole application.</exception>
    /// <exception cref="InvalidSelectorException">The expression selects values instead of elements.</exception>
    public IReadOnlyList<ISwingElement> FindElements(
        ISwingElement element,
        IReadOnlyList<ISwingElement> windows
    )
    {
        ArgumentNullException.ThrowIfNull(argument: element);
        ArgumentNullException.ThrowIfNull(argument: windows);

        // An application search from an element would ignore the element without a message.
        if (!IsElement)
        {
            throw new InvalidOperationException("The locator searches the whole application. Pass only the windows.");
        }

        // The element is the whole document when the expression stays inside it.
        var tree = new ElementTree(_attributes);

        if (IsTreeRequired)
        {
            tree.AddApplication(windows);
        }
        else
        {
            tree.AddElement(tree.Document, element);
        }

        // Find the copy of the element, where the expression starts.
        var context = tree.FindNode(element);

        if (context == null)
        {
            const string Message = "The windows do not contain the element.";
            throw new ArgumentException(Message, nameof(windows));
        }

        var matches = ConvertToElements(tree, context);

        // "//JPanel" inside a panel means the panels it contains. Only a relative path can select the start itself.
        return IsAbsolute
            ? [.. matches.Where(i => !ReferenceEquals(i, element))]
            : matches;
    }

    // Evaluates and returns the controls behind the matches.
    private IReadOnlyList<ISwingElement> ConvertToElements(ElementTree tree, XmlNode context)
    {
        var values = _evaluate(context, new Dictionary<string, object>());

        // Refuse mixed results instead of dropping values without a message.
        if (values.Any(i => i is not XmlElement))
        {
            const string Message = "The locator selects values. Select elements instead.";
            throw new InvalidSelectorException(Message);
        }

        // The element of the application has no control, so it drops out here.
        return [.. values.Cast<XmlElement>().Select(tree.GetElement).OfType<ISwingElement>()];
    }

    #endregion

    #region *** Nested Types ***

    // Copies controls to the document that the XPath engine reads. One search owns it.
    private sealed class ElementTree(IReadOnlySet<string>? attributes)
    {
        // Leads from the copy back to the control.
        private readonly Dictionary<XmlElement, ISwingElement> _elements = [];

        internal XmlDocument Document { get; } = new();

        // Copies every window below one root.
        internal void AddApplication(IReadOnlyList<ISwingElement> windows)
        {
            var root = Document.CreateElement(RootName);
            Document.AppendChild(root);

            foreach (var window in windows)
            {
                AddElement(root, window);
            }
        }

        // Copies a control and everything inside it.
        internal void AddElement(XmlNode parent, ISwingElement element)
        {
            var node = Document.CreateElement(element.Type);
            _elements.Add(node, element);

            foreach (var (name, value) in element.GetAttributes())
            {
                // The expression cannot see the attributes that are left out.
                if (attributes?.Contains(name) != false)
                {
                    node.SetAttribute(name, value);
                }
            }

            parent.AppendChild(node);

            foreach (var child in element.GetChildren())
            {
                AddElement(node, child);
            }
        }

        // Returns the copy of a control, or null when the tree does not contain it.
        internal XmlElement? FindNode(ISwingElement element)
        {
            return _elements.FirstOrDefault(i => ReferenceEquals(i.Value, element)).Key;
        }

        // Returns the control behind a copy, or null for the application.
        internal ISwingElement? GetElement(XmlElement node)
        {
            return _elements.GetValueOrDefault(node);
        }
    }

    #endregion
}
