using System.Diagnostics.CodeAnalysis;

namespace G4.Xpath.Core;

/// <summary>
/// Searches a live element tree with XPath, starting at the root or at a previously located element.
/// </summary>
/// <typeparam name="TElement">The library's own element type, which each result exposes for another search.</typeparam>
/// <remarks>
/// Every G4 XPath library implements this contract for its technology. The start of an absolute path depends on
/// the library.
/// </remarks>
public interface IXPathSearchContext<TElement> where TElement : class
{
    #region *** Methods      ***

    /// <summary>
    /// Evaluates a general XPath expression using the library's native result contract.
    /// </summary>
    /// <param name="xpath">An expression that can return values, live elements, maps or arrays.</param>
    /// <returns>The materialized XPath sequence.</returns>
    IReadOnlyList<object> Evaluate(string xpath);

    /// <summary>
    /// Returns the first live match in expression order, ready for another search.
    /// </summary>
    /// <param name="xpath">A locator relative to this context.</param>
    /// <returns>The selected element.</returns>
    /// <exception cref="NoSuchElementException">The expression selected no elements.</exception>
    /// <exception cref="StaleElementReferenceException">The current element no longer exists.</exception>
    /// <exception cref="InvalidSelectorException">The locator is invalid or selected values.</exception>
    TElement FindElement(string xpath);

    /// <summary>
    /// Returns every live match in expression order, preserving repeated items.
    /// </summary>
    /// <param name="xpath">An expression selecting only elements.</param>
    /// <returns>An empty collection when there are no matches.</returns>
    IReadOnlyList<TElement> FindElements(string xpath);

    /// <summary>
    /// Compiles a locator and describes its execution strategy without walking the tree.
    /// </summary>
    /// <param name="xpath">The XPath to validate and explain.</param>
    /// <returns>The strategy, reason and normalized expression.</returns>
    string GetExecutionPlan(string xpath);

    /// <summary>
    /// Checks for a first match without suppressing selector errors or provider failures.
    /// </summary>
    /// <param name="xpath">An expression selecting only elements.</param>
    /// <param name="element">The selected element, or null for an empty sequence.</param>
    /// <returns>True if a match was found.</returns>
    bool TryFindElement(string xpath, [NotNullWhen(true)] out TElement? element);

    #endregion
}
