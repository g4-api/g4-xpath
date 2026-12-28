using Saxon.Api;

using System.Xml;

namespace G4.Xpath.Core.Evaluation;

/// <summary>
/// Separates XPath compilation from tree traversal and live element ownership.
/// </summary>
internal interface IXPathEvaluator
{
    #region *** Methods      ***

    /// <summary>
    /// Binds static names once and accepts a different document and variable values on every call.
    /// </summary>
    /// <param name="expression">The normalized XPath 3.1 expression.</param>
    /// <param name="namespaces">The namespace URI of each prefix the expression can use.</param>
    /// <param name="variables">The unprefixed names of the variables the expression can use.</param>
    /// <returns>A function that evaluates a context node with the variable values of one call.</returns>
    /// <exception cref="InvalidSelectorException">
    /// The expression does not compile. The returned function reports evaluation errors with the same type.
    /// </exception>
    Func<XmlNode, IReadOnlyDictionary<string, object>, object[]> NewExpression(
        string expression,
        IReadOnlyDictionary<string, string> namespaces,
        IEnumerable<string> variables
    );

    #endregion
}

/// <summary>
/// Evaluates XPath 3.1 over an in-memory XML document with external resource loading disabled.
/// </summary>
internal sealed class SaxonEvaluator : IXPathEvaluator
{
    #region *** Fields       ***

    // Selects the XPath 1.0 conversion rules, which some drivers need for their existing locators.
    private readonly bool _isBackwardsCompatible;

    // Compilers and selectors remain local to each operation on this processor.
    private readonly Processor _processor = new();

    #endregion

    #region *** Constructors ***

    /// <summary>
    /// Evaluates with the standard XPath 3.1 type rules.
    /// </summary>
    internal SaxonEvaluator() : this(isBackwardsCompatible: false)
    {
    }

    /// <summary>
    /// Evaluates XPath 3.1 with a choice of type rules.
    /// </summary>
    /// <param name="isBackwardsCompatible">
    /// True to convert values as XPath 1.0 does, so a comparison such as <c>@text &gt; 5</c> skips text that is not
    /// a number. False to report such text as an error.
    /// </param>
    internal SaxonEvaluator(bool isBackwardsCompatible)
    {
        _isBackwardsCompatible = isBackwardsCompatible;

        // Throw instead of returning null because Saxon otherwise attempts direct resolution.
        _processor.SetResourceResolver(
            _ => throw new UnauthorizedAccessException("External XPath resources are disabled."),
            false
        );
    }

    #endregion

    #region *** Methods      ***

    /// <inheritdoc />
    public Func<XmlNode, IReadOnlyDictionary<string, object>, object[]> NewExpression(
        string expression,
        IReadOnlyDictionary<string, string> namespaces,
        IEnumerable<string> variables
    )
    {
        // Fix the grammar even when the underlying processor supports later extensions.
        var compiler = _processor.NewXPathCompiler();
        compiler.XPathLanguageVersion = "3.1";
        compiler.BackwardsCompatible = _isBackwardsCompatible;

        // Resolve namespace prefixes while compiling the static context.
        foreach (var binding in namespaces)
        {
            compiler.DeclareNamespace(binding.Key, binding.Value);
        }

        // Variable values live only for the duration of the invocation.
        foreach (var name in variables)
        {
            compiler.DeclareVariable(new QName(name));
        }

        // Compile now, so an invalid expression fails before the caller reads any live element.
        var executable = InvokeSaxon(() => compiler.Compile(expression));

        // Return a factory so one compiled expression can serve simultaneous queries.
        return (context, values) =>
        {
            // Wrapping preserves XmlElement identity without synthetic attributes in the XPath data.
            // Each selector owns its context item, so simultaneous queries cannot overwrite it.
            var builder = _processor.NewDocumentBuilder();
            var document = builder.Wrap(context as XmlDocument ?? context.OwnerDocument!);
            var selector = executable.Load();

            // A document can be the context itself. It is wrapped already and has no owner.
            selector.ContextItem = context is XmlDocument
                ? document
                : builder.Wrap(document, context);

            // Bind the current values only after loading a fresh selector for this invocation.
            foreach (var binding in values)
            {
                selector.SetVariable(new QName(binding.Key), XdmValue.MakeValue(binding.Value));
            }

            // Convert eagerly so no Saxon type leaves this class.
            return InvokeSaxon(() => ConvertSequence(selector.Evaluate()));
        };
    }

    private static object[][] ConvertArray(XdmArray array)
    {
        // Keep array members as distinct sequences, including zero-length sequences.
        return [.. array.AsList().Select(ConvertSequence)];
    }

    private static object ConvertItem(XdmItem item)
    {
        // Retain element references until the resolver restores the original COM objects.
        return item switch
        {
            XdmNode node when node.GetUnderlyingXmlNode() is XmlElement element => element,
            XdmNode node => node.StringValue,
            XdmAtomicValue atomic => atomic.Value,
            XdmArray array => ConvertArray(array),
            XdmMap map => map.AsDictionary().ToDictionary(
                pair => pair.Key.Value,
                pair => ConvertSequence(pair.Value)
            ),
            _ => item.ToString()!
        };
    }

    private static object[] ConvertSequence(XdmValue value)
    {
        // Preserve sequence boundaries inside maps and arrays, including empty members.
        return [.. value.GetList().Select(ConvertItem)];
    }

    // Runs one Saxon call and reports its errors with the library's own exception type.
    // The message of the engine is kept, because it names the position and the cause.
    private static T InvokeSaxon<T>(Func<T> operation)
    {
        // Keep the engine out of the public contract, so callers never need a Saxon reference.
        try
        {
            return operation();
        }
        catch (SaxonApiException e)
        {
            throw new InvalidSelectorException(e.Message, e);
        }
    }

    #endregion
}
