namespace CtrlSmart.Agent.Service.Enrollment;

/// <summary>Enrollment did not produce credentials. The message is meant for the person installing.</summary>
internal sealed class EnrollmentException : Exception
{
    /// <summary>Creates the exception.</summary>
    public EnrollmentException()
    {
    }

    /// <summary>Creates the exception with a message for the installer.</summary>
    public EnrollmentException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the underlying failure.</summary>
    public EnrollmentException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
