using CtrlSmart.Agent.Desktop.Input;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Windows.Indicator;

namespace CtrlSmart.Agent.Desktop.Session;

/// <summary>
/// Applies <c>session.control</c> (ADR-0009): switches the viewer's input on or off and keeps the
/// endpoint's notice honest about it ("is viewing" or "is controlling").
/// </summary>
internal sealed class SessionControl(RemoteInput input, ISessionIndicator indicator, Technician technician)
{
    /// <summary>The indicator text for <paramref name="technician"/>.</summary>
    public static string IndicatorText(Technician technician, bool controlling) =>
        $"{technician.DisplayName} ({technician.Email}) is {(controlling ? "controlling" : "viewing")} this screen";

    /// <summary>Switches control on or off.</summary>
    public void Apply(bool enabled)
    {
        input.SetEnabled(enabled);
        indicator.SetMessage(IndicatorText(technician, enabled));
    }
}
