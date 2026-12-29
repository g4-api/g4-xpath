/*
 * RESOURCES
 * https://learn.microsoft.com/en-us/windows/win32/api/objidl/nn-objidl-irunningobjecttable
 */
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;

namespace G4.Xpath.Sap.Com;

/// <summary>
/// Finds the objects that running programs share through the Windows running object table.
/// </summary>
/// <remarks>
/// .NET has no method for this. Reading the table directly needs no SAP component and works for 32-bit and 64-bit
/// SAP GUI.
/// </remarks>
[SupportedOSPlatform("windows")]
internal static partial class RunningObjects
{
    #region *** Constants    ***

    // E_ACCESSDENIED: the entry belongs to another user or integrity level.
    internal const int AccessDenied = unchecked((int)0x80070005);

    // Windows puts this character before the name of an entry, for example !SAPGUI.
    private const char Delimiter = '!';

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Finds a shared object by its name.
    /// </summary>
    /// <param name="name">The entry name without its delimiter.</param>
    /// <returns>The object, which the caller releases, or null when no program shares this name.</returns>
    /// <exception cref="COMException">Windows denied access to the entry.</exception>
    internal static object? GetObject(string name)
    {
        // Every object of the lookup is released at the end. The result gets a reference of its own.
        using var scope = new ComScope();
        Marshal.ThrowExceptionForHR(NativeMethods.GetRunningObjectTable(0, out var tablePointer));
        var table = (IRunningObjectTable)NewObject(tablePointer, scope);

        // Reading an entry name needs a context.
        Marshal.ThrowExceptionForHR(NativeMethods.CreateBindCtx(0, out var contextPointer));
        var context = (IBindCtx)NewObject(contextPointer, scope);
        // List the entries of all programs. The list is a COM object too.
        table.EnumRunning(out var entries);
        scope.Add(entries);

        // Read one entry at a time and stop at the first object with this name.
        var monikers = new IMoniker[1];

        // Every entry belongs to the scope, also when it has another name.
        while (entries.Next(celt: 1, monikers, pceltFetched: IntPtr.Zero) == 0)
        {
            scope.Add(monikers[0]);
            var source = GetObject(table, context, monikers[0], name);
            if (source != null)
            {
                return source;
            }
        }

        // The program does not run.
        return null;
    }

    // Opens one entry when it has the requested name. A program that just closed can leave an entry that no longer
    // opens, so only a denied access is an error.
    private static object? GetObject(
        IRunningObjectTable table,
        IBindCtx context,
        IMoniker moniker,
        string name
    )
    {
        try
        {
            // Windows does not distinguish case in these names.
            moniker.GetDisplayName(context, pmkToLeft: null, out var displayName);
            var entryName = displayName.TrimStart(Delimiter);
            if (!entryName.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            // The program that shares the object must still run.
            Marshal.ThrowExceptionForHR(table.GetObject(moniker, out var source));

            return source;
        }
        catch (COMException e) when (e.HResult != AccessDenied)
        {
            // Continue with the next entry.
            return null;
        }
    }

    // Wraps a pointer that Windows returned. The scope releases the wrapper.
    private static object NewObject(nint pointer, ComScope scope)
    {
        // Wrap the pointer first, so the object stays alive when the pointer is released.
        try
        {
            return scope.Add(Marshal.GetObjectForIUnknown(pointer))!;
        }
        finally
        {
            // The wrapper holds its own reference, so drop the returned one.
            Marshal.Release(pointer);
        }
    }

    #endregion

    #region *** Nested Types ***

    // Declares the Windows functions that open the table. They return pointers, because generated imports do not
    // support these interfaces.
    private static partial class NativeMethods
    {
        // Creates the context that reading an entry name requires.
        [LibraryImport("ole32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int CreateBindCtx(int reserved, out nint context);

        // Opens the table of the current Windows user.
        [LibraryImport("ole32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static partial int GetRunningObjectTable(int reserved, out nint table);
    }

    #endregion
}
