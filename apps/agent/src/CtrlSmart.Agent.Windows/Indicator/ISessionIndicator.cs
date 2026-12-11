namespace CtrlSmart.Agent.Windows.Indicator;

/// <summary>The on-screen notice that a session is running (brief §8.3). Disposing it hides it.</summary>
public interface ISessionIndicator : IDisposable
{
    /// <summary>Replaces the notice's text, e.g. when the technician takes or gives back control.</summary>
    void SetMessage(string message);
}
