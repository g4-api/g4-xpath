using System.Text.Json;

using G4.Xpath.Core;
using G4.Xpath.Core.Evaluation;
using G4.Xpath.Core.Planning;

namespace G4.Xpath.Swing;

/// <summary>
/// Compiles XPath 3.1 locators for Java Swing control trees.
/// </summary>
/// <remarks>
/// A resolver keeps compiled locators and no control. Share one instance between all threads of a program, so a
/// repeated locator is compiled once.
/// </remarks>
public sealed class XPathResolver
{
    #region *** Constants    ***

    // Enough for the locators of a large flow. The oldest one leaves when another needs the place.
    private const int CacheCapacity = 256;

    #endregion

    #region *** Fields       ***

    // Locators are often written for XPath 1.0, so its type conversions stay, such as "@index > 5".
    private readonly SaxonEvaluator _evaluator = new(isBackwardsCompatible: true);

    // Holds the compiled locators. They are safe to share between searches.
    private readonly PlanCache<XPathLocator> _locators = new(CacheCapacity);

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Compiles a locator, or returns the one an earlier call compiled.
    /// </summary>
    /// <param name="expression">The XPath 3.1 expression.</param>
    /// <param name="scope">One of the <see cref="XPathScopes"/> names.</param>
    /// <returns>The locator.</returns>
    /// <exception cref="ArgumentException">The scope is unknown.</exception>
    /// <exception cref="InvalidSelectorException">The expression is empty or invalid.</exception>
    /// <exception cref="UnauthorizedAccessException">
    /// The expression names a function that reads files, web addresses or environment variables.
    /// </exception>
    public XPathLocator GetLocator(string expression, string scope)
    {
        // An empty locator is a selector error, because it often comes from missing test data.
        if (string.IsNullOrWhiteSpace(expression))
        {
            throw new InvalidSelectorException("The XPath expression is empty.");
        }

        // Refuse unknown names, because the scope changes the meaning of a path.
        if (scope is not (XPathScopes.Document or XPathScopes.Element))
        {
            throw new ArgumentException($"Unknown XPath scope '{scope}'.", nameof(scope));
        }

        // Serialize the parts, so no expression can look like another one with a different scope.
        var key = JsonSerializer.Serialize(new { expression, scope });

        // Report every kind of invalid text with one exception type.
        try
        {
            return _locators.GetPlan(
                key,
                newPlan: () => NewLocator(expression, scope),
                isHit: out _
            );
        }
        catch (FormatException e) when (e is not InvalidSelectorException)
        {
            throw new InvalidSelectorException(e.Message, e);
        }
    }

    // Analyzes and compiles one expression.
    private XPathLocator NewLocator(string expression, string scope)
    {
        // Apply the resource policy first, so a blocked function never reaches the engine.
        var source = QuerySource.ReadSource(expression);
        source.AssertFunctions();

        // An absolute path stays inside the element, so it cannot share an expression with a step that leaves it.
        var isElement = scope == XPathScopes.Element;
        var isAbsolute = source.TestAbsolutePath();
        var isLeaving = isElement && isAbsolute && source.TestLeavingStep();

        if (isLeaving)
        {
            const string Message = "The expression combines a path from the parent or a sibling of the element with " +
                "an absolute path, which starts at the element. Start every path with '.'.";
            throw new InvalidSelectorException(Message);
        }

        // The engine reports syntax errors here, before anybody reads the application.
        var evaluate = _evaluator.NewExpression(
            source.Text,
            namespaces: new Dictionary<string, string>(),
            variables: []
        );

        return new XPathLocator(evaluate, source.GetAttributes())
        {
            IsAbsolute = isAbsolute,
            IsElement = isElement,
            IsTreeRequired = !isElement || (!isAbsolute && source.TestParentAxis())
        };
    }

    #endregion
}
