using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace G4.Xpath.Sap.Com;

/// <summary>
/// Owns the COM references that one operation receives from SAP GUI and releases them at its end.
/// </summary>
/// <remarks>
/// .NET shares one wrapper between all holders of the same COM object and counts how often it was received. The
/// scope releases exactly what it received, so an object that the program also holds stays usable.
/// </remarks>
[SupportedOSPlatform("windows")]
internal sealed class ComScope : IDisposable
{
    #region *** Fields       ***

    // Counts the references by wrapper identity, because SAP GUI returns the same object several times.
    private readonly Dictionary<object, int> _references = new(ReferenceEqualityComparer.Instance);

    #endregion

    #region *** Properties   ***

    /// <summary>
    /// Gets the objects that this scope received, so a test can check that they were released.
    /// </summary>
    internal IReadOnlyCollection<object> Sources => _references.Keys;

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Takes ownership of one reference that a call returned.
    /// </summary>
    /// <param name="source">The returned value.</param>
    /// <returns>The same value. Null and values that are not COM objects need no release.</returns>
    internal object? Add(object? source)
    {
        // Only COM wrappers count references.
        if (source != null && Marshal.IsComObject(source))
        {
            _references[source] = _references.GetValueOrDefault(source) + 1;
        }

        // Return the value, so a call and its registration fit in one statement.
        return source;
    }

    /// <summary>
    /// Releases every reference that is still in the scope.
    /// </summary>
    public void Dispose()
    {
        // Release the objects in any order, because each wrapper counts on its own.
        foreach (var (source, count) in _references)
        {
            // Release only the references of this scope. Other holders keep theirs.
            try
            {
                for (var index = 0; index < count; index++)
                {
                    Marshal.ReleaseComObject(source);
                }
            }
            catch (InvalidComObjectException)
            {
                // The caller released the shared wrapper completely, so nothing is left to release.
                continue;
            }
        }

        // A second call has nothing left to release.
        _references.Clear();
    }

    /// <summary>
    /// Gives the caller a reference of its own, which the scope does not release.
    /// </summary>
    /// <param name="source">The object to hand over.</param>
    /// <returns>The same object.</returns>
    internal object Detach(object source)
    {
        // Objects that are not COM objects have no reference to hand over.
        if (!Marshal.IsComObject(source))
        {
            return source;
        }

        // Hand over a reference of the scope when it has one.
        var count = _references.GetValueOrDefault(source);
        if (count > 0)
        {
            _references[source] = count - 1;

            return source;
        }

        // Otherwise the object belongs to someone else, or it was handed over already. Receive it once more.
        var pointer = Marshal.GetIUnknownForObject(source);
        try
        {
            return Marshal.GetObjectForIUnknown(pointer);
        }
        finally
        {
            // The wrapper holds its own reference, so drop the temporary one.
            Marshal.Release(pointer);
        }
    }

    #endregion
}
