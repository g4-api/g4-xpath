namespace G4.Xpath.Sap;

/// <summary>
/// Names the reasons why a program cannot connect to SAP GUI.
/// </summary>
public static class SapGuiErrors
{
    #region *** Constants    ***

    /// <summary>
    /// SAP GUI runs as another Windows user or with another integrity level.
    /// </summary>
    public const string AccessDenied = "AccessDenied";

    /// <summary>
    /// SAP GUI does not run for the current Windows user.
    /// </summary>
    public const string NotRunning = "NotRunning";

    /// <summary>
    /// SAP GUI Scripting is turned off in the SAP GUI options.
    /// </summary>
    public const string ScriptingDisabled = "ScriptingDisabled";

    /// <summary>
    /// No session is open, or no session has the requested identifier.
    /// </summary>
    public const string SessionNotFound = "SessionNotFound";

    /// <summary>
    /// Several sessions are open, and the program did not name one.
    /// </summary>
    public const string SessionNotSelected = "SessionNotSelected";

    #endregion
}
