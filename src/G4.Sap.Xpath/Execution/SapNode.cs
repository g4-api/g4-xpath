namespace G4.Sap.Xpath.Execution;

/// <summary>
/// Holds one visited object, its identity and its position in the tree.
/// </summary>
/// <param name="Element">The live object.</param>
/// <param name="Type">The type, read once.</param>
/// <param name="Path">The child positions from the root, which give the document order.</param>
internal sealed record SapNode(ISapElement Element, string Type, int[] Path)
{
    #region *** Properties   ***

    // The children after the first read. Null means that SAP GUI was not asked yet.
    internal IReadOnlyList<SapNode>? Children { get; set; }

    // The name that a step compares.
    internal string Name { get; } = SapAttributes.ConvertToName(Type);

    #endregion

    #region *** Methods      ***

    /// <inheritdoc />
    public bool Equals(SapNode? other)
    {
        // Each object is visited once, so the instance is its identity.
        return ReferenceEquals(this, other);
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
    }

    #endregion
}
