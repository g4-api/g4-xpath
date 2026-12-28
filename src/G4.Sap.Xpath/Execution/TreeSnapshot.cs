using System.Xml;

namespace G4.Sap.Xpath.Execution;

/// <summary>
/// Holds what a search read from SAP GUI. Later stages use only this copy.
/// </summary>
internal sealed class TreeSnapshot
{
    #region *** Properties   ***

    // The node where the evaluation starts. Null when the matches are already known.
    internal XmlNode? Context { get; init; }

    // Finds the source of each copied element by its instance.
    internal IReadOnlyDictionary<XmlElement, Match> Elements { get; init; } = new Dictionary<XmlElement, Match>();

    // The finished result of a search that did not need the XPath engine.
    internal IReadOnlyList<Match> Matches { get; init; } = [];

    #endregion

    #region *** Nested Types ***

    /// <summary>
    /// Holds one object with an identity that needs no further SAP GUI call.
    /// </summary>
    /// <param name="Element">The live object, for the host only.</param>
    /// <param name="Id">The absolute identifier.</param>
    /// <param name="Type">The scripting type.</param>
    internal sealed record Match(ISapElement Element, string Id, string Type);

    #endregion
}
