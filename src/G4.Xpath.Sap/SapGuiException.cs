namespace G4.Xpath.Sap;

/// <summary>
/// Indicates that a program cannot connect to SAP GUI.
/// </summary>
/// <remarks>
/// <see cref="Error"/> tells the program what to correct. The message explains it to a person.
/// </remarks>
/// <param name="error">One of the <see cref="SapGuiErrors"/> values.</param>
/// <param name="message">The reason and the correction.</param>
/// <param name="innerException">The underlying failure, or null when there is none.</param>
public sealed class SapGuiException(
    string error,
    string message,
    Exception? innerException
) : InvalidOperationException(message, innerException)
{
    #region *** Constructors ***

    /// <summary>
    /// Reports the most common cause with a general message.
    /// </summary>
    public SapGuiException() : this("SAP GUI is not available.")
    {
    }

    /// <summary>
    /// Reports the most common cause without an underlying error.
    /// </summary>
    /// <param name="message">The reason and the correction.</param>
    public SapGuiException(string message) : this(message, innerException: null)
    {
    }

    /// <summary>
    /// Reports the most common cause and keeps the original error for diagnosis.
    /// </summary>
    /// <param name="message">The reason and the correction.</param>
    /// <param name="innerException">The underlying failure.</param>
    public SapGuiException(string message, Exception? innerException)
        : this(SapGuiErrors.NotRunning, message, innerException)
    {
    }

    #endregion

    #region *** Properties   ***

    /// <summary>
    /// Gets the cause, which is one of the <see cref="SapGuiErrors"/> values.
    /// </summary>
    public string Error { get; } = error;

    #endregion
}
