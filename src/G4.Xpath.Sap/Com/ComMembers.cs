using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace G4.Xpath.Sap.Com;

/// <summary>
/// Calls SAP GUI Scripting members by name, so the library needs no SAP type library.
/// </summary>
internal static class ComMembers
{
    #region *** Constants    ***

    // DISP_E_MEMBERNOTFOUND: the object has the name but does not support this kind of access.
    private const int MemberNotFound = unchecked((int)0x80020003);

    // DISP_E_UNKNOWNNAME: the object has no member with this name.
    private const int UnknownName = unchecked((int)0x80020006);

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Calls a scripting method.
    /// </summary>
    /// <param name="source">The scripting object.</param>
    /// <param name="name">The method name.</param>
    /// <param name="arguments">The arguments in their declared order.</param>
    /// <returns>The result, or null when the method returns none.</returns>
    internal static object? InvokeMethod(object source, string name, params object[] arguments)
    {
        return InvokeMember(source, name, BindingFlags.InvokeMethod, arguments);
    }

    /// <summary>
    /// Reads a property that the object always has.
    /// </summary>
    /// <param name="source">The scripting object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The value, which can be null.</returns>
    internal static object? GetProperty(object source, string name)
    {
        return InvokeMember(source, name, BindingFlags.GetProperty, arguments: []);
    }

    /// <summary>
    /// Reads a property that some types do not have.
    /// </summary>
    /// <param name="source">The scripting object.</param>
    /// <param name="name">The property name.</param>
    /// <param name="value">The value, or null when the property is missing or empty.</param>
    /// <returns>True when the property has a value.</returns>
    internal static bool TryGetProperty(
        object source,
        string name,
        [NotNullWhen(true)] out object? value
    )
    {
        // Ask for the value directly, because a separate test costs another call to SAP GUI.
        try
        {
            value = GetProperty(source, name);
        }
        catch (Exception e) when (TestMissingMember(e))
        {
            // Other failures, such as a closed session, still reach the caller.
            value = null;
        }

        // An empty value and a missing property mean the same to a search.
        return value != null;
    }

    // Runs one late-bound call and reports the failure of SAP GUI instead of the reflection wrapper.
    private static object? InvokeMember(
        object source,
        string name,
        BindingFlags access,
        object[] arguments
    )
    {
        // Calls to SAP GUI must not depend on the language of Windows.
        try
        {
            return source.GetType().InvokeMember(
                name,
                access,
                binder: null,
                target: source,
                arguments,
                CultureInfo.InvariantCulture
            );
        }
        catch (TargetInvocationException e) when (e.InnerException != null)
        {
            // Keep the original stack trace. The second statement only satisfies the compiler.
            ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }

    // Tells a missing member from a failed call. COM objects and .NET objects report it differently.
    private static bool TestMissingMember(Exception exception)
    {
        return exception is MissingMemberException
            || exception is COMException { HResult: MemberNotFound or UnknownName };
    }

    #endregion
}
