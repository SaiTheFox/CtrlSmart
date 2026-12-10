namespace CtrlSmart.Agent.Desktop.Capture;

/// <summary>The screen cannot be captured at all (no display, no Desktop Duplication); the session cannot start.</summary>
internal sealed class ScreenCaptureException(string message, Exception? innerException = null)
    : Exception(message, innerException);
