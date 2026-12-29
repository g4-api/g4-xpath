using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using G4.Xpath.Core;
using G4.Xpath.Sap.Com;

namespace G4.Xpath.Sap;

/// <summary>
/// Searches SAP GUI for Windows with XPath 3.1 and returns native SAP GUI Scripting objects.
/// </summary>
/// <remarks>
/// <para>
/// Use the members on the thread that owns the SAP GUI Scripting objects. An instance is not safe for several
/// threads at the same time.
/// </para>
/// <para>
/// A search releases every COM object that it reads. Each result has a reference of its own, which belongs to the
/// caller and stays valid after <see cref="Dispose"/>.
/// </para>
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class SapGui : IXPathSearchContext<object>, IDisposable
{
    #region *** Constants    ***

    // The name under which SAP Logon shares itself in the running object table.
    private const string EntryName = "SAPGUI";

    // Shared by all instances without their own settings, so repeated locators compile once.
    private static readonly XPathResolver DefaultResolver = new();

    #endregion

    #region *** Fields       ***

    // The GuiApplication object, which finds absolute identifiers.
    private readonly object _application;

    // Holds the references that this instance received while it connected. Objects of the caller are not in it.
    private readonly ComScope _connection;

    // Compiles and runs the locators.
    private readonly XPathResolver _resolver;

    // The object where searches start.
    private readonly object _source;

    // Set by Dispose, because the connection is no longer valid then.
    private bool _isDisposed;

    #endregion

    #region *** Constructors ***

    // Keeps a finished connection. The factory methods create the instances.
    private SapGui(ComScope connection, object application, object source, XPathResolver resolver)
    {
        _application = application;
        _connection = connection;
        _resolver = resolver;
        _source = source;
    }

    #endregion

    #region *** Methods      ***

    /// <summary>
    /// Connects to the only open session of the running SAP GUI.
    /// </summary>
    /// <returns>A context that searches the whole session.</returns>
    /// <exception cref="SapGuiException">
    /// SAP GUI is not available, or the number of open sessions is not one.
    /// </exception>
    public static SapGui Attach()
    {
        return Attach(sessionId: null, DefaultResolver, RunningObjects.GetObject);
    }

    /// <summary>
    /// Connects to one session of the running SAP GUI.
    /// </summary>
    /// <param name="sessionId">The absolute identifier, such as <c>/app/con[0]/ses[1]</c>.</param>
    /// <returns>A context that searches the whole session.</returns>
    /// <exception cref="SapGuiException">SAP GUI is not available, or the session is not open.</exception>
    public static SapGui Attach(string sessionId)
    {
        return Attach(sessionId, DefaultResolver);
    }

    /// <summary>
    /// Connects to one session of the running SAP GUI with your own search settings.
    /// </summary>
    /// <param name="sessionId">The absolute identifier, such as <c>/app/con[0]/ses[1]</c>.</param>
    /// <param name="resolver">The resolver with the settings. Several contexts can share it.</param>
    /// <returns>A context that searches the whole session.</returns>
    /// <exception cref="SapGuiException">SAP GUI is not available, or the session is not open.</exception>
    public static SapGui Attach(string sessionId, XPathResolver resolver)
    {
        // An empty identifier is a mistake of the caller, not a request for the only session.
        ArgumentException.ThrowIfNullOrWhiteSpace(argument: sessionId);
        ArgumentNullException.ThrowIfNull(argument: resolver);

        // Look in the table that Windows keeps for the current user.
        return Attach(sessionId, resolver, RunningObjects.GetObject);
    }

    /// <summary>
    /// Connects through a replaceable lookup, so tests can run without SAP GUI.
    /// </summary>
    /// <param name="sessionId">The absolute identifier, or null for the only open session.</param>
    /// <param name="resolver">The resolver with the settings.</param>
    /// <param name="getObject">Finds an object that a running program shares.</param>
    /// <returns>A context that searches the whole session.</returns>
    internal static SapGui Attach(
        string? sessionId,
        XPathResolver resolver,
        Func<string, object?> getObject
    )
    {
        // The connection keeps the application and the session until Dispose.
        var connection = new ComScope();
        try
        {
            var application = NewApplication(connection, getObject);

            // Without an identifier, the choice must be unambiguous.
            var session = sessionId == null
                ? GetSession(application, connection)
                : FindSession(application, connection, sessionId);

            return new SapGui(connection, application, session, resolver);
        }
        catch
        {
            // No instance exists, so nobody else releases the references.
            connection.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Uses a scripting object that the program already has.
    /// </summary>
    /// <param name="source">A session, which is searched as a whole, or a window or control.</param>
    /// <returns>A context that starts at the object. The object stays under the control of the caller.</returns>
    /// <exception cref="ArgumentException">The object is not a SAP GUI Scripting object.</exception>
    public static SapGui FromObject(object source)
    {
        return FromObject(source, DefaultResolver);
    }

    /// <summary>
    /// Uses a scripting object that the program already has, with your own search settings.
    /// </summary>
    /// <param name="source">A session, which is searched as a whole, or a window or control.</param>
    /// <param name="resolver">The resolver with the settings. Several contexts can share it.</param>
    /// <returns>A context that starts at the object. The object stays under the control of the caller.</returns>
    /// <exception cref="ArgumentException">The object is not a SAP GUI Scripting object.</exception>
    public static SapGui FromObject(object source, XPathResolver resolver)
    {
        // Require both parts before the first call to SAP GUI.
        ArgumentNullException.ThrowIfNull(argument: source);
        ArgumentNullException.ThrowIfNull(argument: resolver);

        // Refuse other objects now, because a search in them finds nothing and gives no reason.
        if (!ComMembers.TryGetProperty(source, name: "Type", out _))
        {
            var message = $"The object of type '{source.GetType().Name}' is not a SAP GUI Scripting object.";
            throw new ArgumentException(message, nameof(source));
        }

        // Find the application above the object. Keep only what this instance needs.
        var connection = new ComScope();
        try
        {
            var application = GetApplication(source, connection);

            return new SapGui(connection, application, source, resolver);
        }
        catch
        {
            // No instance exists, so nobody else releases the references.
            connection.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Releases the objects that this instance received while it connected.
    /// </summary>
    /// <remarks>
    /// Located objects and an object that was passed to <c>FromObject</c> stay valid.
    /// </remarks>
    public void Dispose()
    {
        _connection.Dispose();
        _isDisposed = true;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Elements in the result are SAP GUI Scripting objects. Attributes are strings.
    /// </remarks>
    public IReadOnlyList<object> Evaluate(string xpath)
    {
        // The scope receives everything that this search reads.
        using var scope = new ComScope();
        var values = NewContext(scope).Evaluate(xpath);

        // Replace the elements before the scope releases everything that is not a result.
        return [.. values.Select(value => ConvertResult(value, scope))];
    }

    /// <inheritdoc />
    public object FindElement(string xpath)
    {
        // Name the locator in the error, because the caller often builds it from data.
        if (TryFindElement(xpath, out var element))
        {
            return element;
        }

        throw new NoSuchElementException($"The XPath '{xpath}' did not match any SAP GUI element.");
    }

    /// <inheritdoc />
    public IReadOnlyList<object> FindElements(string xpath)
    {
        // The scope receives everything that this search reads.
        using var scope = new ComScope();
        var elements = NewContext(scope).FindElements(xpath);

        // Hand the matches over before the scope releases everything else.
        return [.. elements.Select(element => ConvertResult(element, scope))];
    }

    /// <inheritdoc />
    public string GetExecutionPlan(string xpath)
    {
        using var scope = new ComScope();

        return NewContext(scope).GetExecutionPlan(xpath);
    }

    /// <inheritdoc />
    public bool TryFindElement(string xpath, [NotNullWhen(true)] out object? element)
    {
        // Hand over only the first match. The scope releases the others.
        using var scope = new ComScope();
        var isFound = NewContext(scope).TryFindElement(xpath, out var match);
        element = isFound
            ? ConvertResult(match!, scope)
            : null;

        // The caller decides whether a missing element is an error.
        return isFound;
    }

    // Replaces located elements with their scripting objects, including those inside maps and arrays.
    // Other values are already plain CLR objects.
    private static object ConvertResult(object value, ComScope scope)
    {
        // Test arrays of sequences first, because CLR arrays are covariant.
        return value switch
        {
            XPathElement { Element: ComSapElement element } => scope.Detach(element.Source),
            object[][] array => array.Select(ConvertSequence).ToArray(),
            Dictionary<object, object[]> map => map.ToDictionary(
                pair => pair.Key,
                pair => ConvertSequence(pair.Value)
            ),
            _ => value
        };

        // Converts one member and keeps its boundary, so an empty member stays in its place.
        object[] ConvertSequence(object[] sequence)
        {
            return [.. sequence.Select(item => ConvertResult(item, scope))];
        }
    }

    // Opens the session that the caller named.
    private static object FindSession(object application, ComScope connection, string sessionId)
    {
        // The identifier can also name a window or a control, which is not a session.
        var source = ComMembers.InvokeMethod(application, "FindById", sessionId, false);
        var session = connection.Add(source);
        if (session != null && SapAttributes.TestSession(GetType(session)))
        {
            return session;
        }

        // Help the caller to correct the identifier.
        var message = $"The SAP GUI session '{sessionId}' is not open. {GetSessionList(application, connection)}";
        throw new SapGuiException(SapGuiErrors.SessionNotFound, message, innerException: null);
    }

    // Climbs from an object to the application above it. An object without one resolves identifiers itself.
    private static object GetApplication(object source, ComScope connection)
    {
        // Release the objects on the way. Only the application is needed later.
        using var scope = new ComScope();
        ISapElement? current = new ComSapElement(source, application: source, scope);
        while (current != null && current.Type != ComSapElement.ApplicationType)
        {
            current = current.GetParent();
        }

        // Do not take ownership of an application that the caller passed in.
        if (current is not ComSapElement application || ReferenceEquals(application.Source, source))
        {
            return source;
        }

        // Move the application to the connection, which keeps it until Dispose.
        return connection.Add(scope.Detach(application.Source))!;
    }

    // Opens the only session. A silent choice between several sessions can change the wrong one.
    private static object GetSession(object application, ComScope connection)
    {
        // Collect the sessions of all connections.
        var sessions = GetSessions(application, connection);
        if (sessions.Count == 1)
        {
            return sessions[0].Source;
        }

        // Without a session, the user must log on first.
        if (sessions.Count == 0)
        {
            const string Closed = "SAP GUI has no open session. Open a connection in SAP Logon.";
            throw new SapGuiException(SapGuiErrors.SessionNotFound, Closed, innerException: null);
        }

        // With several sessions, only the caller knows the right one.
        var message = $"SAP GUI has several open sessions. Pass one to Attach. {GetSessionList(application, connection)}";
        throw new SapGuiException(SapGuiErrors.SessionNotSelected, message, innerException: null);
    }

    // Describes the open sessions for an error message.
    private static string GetSessionList(object application, ComScope connection)
    {
        // Read the list again, because a session can close at any time.
        var identifiers = GetSessions(application, connection).Select(session => session.Id);

        return $"Open sessions: {string.Join(", ", identifiers)}.";
    }

    // Lists the sessions of all connections. SAP GUI keeps them two levels below the application.
    private static IReadOnlyList<ComSapElement> GetSessions(object application, ComScope connection)
    {
        var root = new ComSapElement(application, application, connection);

        // Skip connections that are still logging on, because they have no session yet.
        return
        [
            .. root
                .GetChildren()
                .SelectMany(item => item.GetChildren())
                .Where(item => SapAttributes.TestSession(item.Type))
                .Cast<ComSapElement>()
        ];
    }

    // Reads the scripting type of an object, or an empty string when it has none.
    private static string GetType(object source)
    {
        return ComMembers.TryGetProperty(source, name: "Type", out var type)
            ? type.ToString() ?? string.Empty
            : string.Empty;
    }

    // Opens the scripting engine of the running SAP Logon and explains each reason for a failure.
    private static object NewApplication(ComScope connection, Func<string, object?> getObject)
    {
        // Find SAP Logon first. Windows hides it from other users and integrity levels.
        object? entry;
        try
        {
            entry = connection.Add(getObject(EntryName));
        }
        catch (COMException e) when (e.HResult == RunningObjects.AccessDenied)
        {
            throw NewAccessException(e);
        }

        // Without an entry, nothing can answer.
        if (entry == null)
        {
            const string Message = "SAP GUI is not running for this Windows user. Start SAP Logon as the same user " +
                "and integrity level (elevated or not) as this program.";
            throw new SapGuiException(SapGuiErrors.NotRunning, Message, innerException: null);
        }

        // Ask for the engine. SAP GUI refuses when scripting is turned off.
        COMException? failure = null;
        try
        {
            var application = connection.Add(ComMembers.InvokeMethod(entry, "GetScriptingEngine"));
            if (application != null)
            {
                return application;
            }
        }
        catch (COMException e) when (e.HResult == RunningObjects.AccessDenied)
        {
            throw NewAccessException(e);
        }
        catch (COMException e)
        {
            failure = e;
        }

        // An empty answer and a refusal have the same cause.
        const string Disabled = "SAP GUI Scripting is turned off. Turn it on in SAP GUI Options > Accessibility & " +
            "Scripting > Scripting, or ask your SAP administrator.";
        throw new SapGuiException(SapGuiErrors.ScriptingDisabled, Disabled, failure);

        // Explains the Windows rule for calls between two programs.
        static SapGuiException NewAccessException(COMException innerException)
        {
            const string Message = "Windows denied access to SAP GUI. Run this program as the same Windows user and " +
                "integrity level (elevated or not) as SAP Logon.";

            return new SapGuiException(SapGuiErrors.AccessDenied, Message, innerException);
        }
    }

    // Opens the starting object for one search. The scope receives every object that the search reads.
    private XPathElement NewContext(ComScope scope)
    {
        // The connection is gone after Dispose, so a search would fail with an unclear COM error.
        ObjectDisposedException.ThrowIf(_isDisposed, instance: this);

        // A session is searched from above, so it can be the first step of a path.
        var element = new ComSapElement(_source, _application, scope);

        return SapAttributes.TestSession(element.Type)
            ? _resolver.GetSession(element)
            : _resolver.GetElement(element);
    }

    #endregion
}
