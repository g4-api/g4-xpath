namespace G4.Xpath.Core.Planning;

/// <summary>
/// Describes one step of a path that can run directly on the live tree.
/// </summary>
/// <param name="IsDescendant">True for <c>//</c>, which searches all levels. False for one level.</param>
/// <param name="Name">The element name, or <c>*</c> for every element.</param>
/// <param name="Predicates">The conditions in the order XPath applies them.</param>
internal sealed record PathStep(
    bool IsDescendant,
    string Name,
    IReadOnlyList<PathStep.Predicate> Predicates
)
{
    #region *** Nested Types ***

    /// <summary>
    /// Describes one condition: a position or an attribute that equals a value.
    /// </summary>
    /// <param name="Position">The position from 1, or 0 for an attribute condition.</param>
    /// <param name="Attribute">The attribute name, or an empty string for a position.</param>
    /// <param name="Value">The text that the attribute must equal.</param>
    internal sealed record Predicate(int Position, string Attribute, string Value);

    #endregion
}
