using System.ComponentModel;
using System.Diagnostics;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Windows.Input;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Desktop.Input;

/// <summary>
/// Applies the viewer's input messages from the data channel (ADR-0009): only while control is
/// on, only messages that pass validation, and never leaving a key or button held down. Turning
/// control off, <c>input.release</c> and disposal release everything this session pressed.
/// <c>input.text</c> is typed in the background (ADR-0012); turning control off stops it.
/// Called from the data channel's thread, the pipe's and the typing task, so all state is behind one lock.
/// </summary>
internal sealed partial class RemoteInput : IDisposable
{
    /// <summary>Distinct reasons for ignoring input that get logged, so a bad viewer cannot flood the log.</summary>
    private const int MaxReportedDrops = 20;

    private readonly Lock _gate = new();
    private readonly HashSet<KeyScanCode> _heldKeys = [];
    private readonly HashSet<PointerButton> _heldButtons = [];
    private readonly HashSet<string> _reportedDrops = new(StringComparer.Ordinal);
    private readonly IInputInjector _injector;
    private readonly ILogger _logger;
    private readonly TextTyper _typer;
    private bool _enabled;
    private bool _refused;

    /// <summary>Creates it with control off.</summary>
    public RemoteInput(IInputInjector injector, ILogger logger)
        : this(injector, logger, TextTyper.DefaultPause)
    {
    }

    /// <summary>Creates it with control off, pausing <paramref name="typingPause"/> between typed chunks.</summary>
    public RemoteInput(IInputInjector injector, ILogger logger, TimeSpan typingPause)
    {
        _injector = injector;
        _logger = logger;
        _typer = new TextTyper(TypeChunk, typingPause);
    }

    /// <summary>Completes once all text received so far has been typed or dropped.</summary>
    public Task TypingIdle => _typer.Idle;

    /// <summary>Switches control on or off (<c>session.control</c>). Off releases everything held.</summary>
    public void SetEnabled(bool enabled)
    {
        lock (_gate)
        {
            if (_enabled == enabled)
            {
                return;
            }

            _enabled = enabled;
            if (!enabled)
            {
                _typer.Cancel();
                ReleaseHeld();
            }
        }

        LogControl(_logger, enabled ? "on" : "off");
    }

    /// <summary>Applies one data channel message (a protocol envelope).</summary>
    public void Apply(string frame)
    {
        var parsed = MessageParser.Parse(frame);
        lock (_gate)
        {
            if (!_enabled)
            {
                Drop("input while control is off");
                return;
            }

            if (parsed.Outcome != ParseOutcome.Ok)
            {
                Drop(parsed.Outcome == ParseOutcome.UnknownType ? $"unknown type {parsed.Envelope!.Type}" : "invalid message");
                return;
            }

            ApplyPayload(parsed.Payload!);
        }
    }

    /// <summary>Releases everything held and ignores any later input.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _enabled = false;
            _typer.Cancel();
            ReleaseHeld();
        }
    }

    private void ApplyPayload(object payload)
    {
        switch (payload)
        {
            case InputMovePayload { IsValid: true } move:
                Inject(() => _injector.MoveTo(move.X, move.Y));
                break;
            case InputButtonPayload { IsValid: true } button:
                PressButton(ToPointerButton(button.Button), button.Pressed);
                break;
            case InputWheelPayload { IsValid: true } wheel:
                Inject(() => _injector.Wheel(wheel.Dx, wheel.Dy));
                break;
            case InputKeyPayload { IsValid: true } key when KeyScanCodes.TryGet(key.Code, out var scanCode):
                PressKey(scanCode, key.Pressed);
                break;
            case InputKeyPayload { IsValid: true } key:
                Drop($"unknown key {key.Code}");
                break;
            case InputReleasePayload:
                ReleaseHeld();
                break;
            case InputTextPayload { IsValid: true } text when !_typer.Enqueue(text.Text):
                Drop("text while too much is still being typed");
                break;
            case InputTextPayload { IsValid: true }:
                break;
            default:
                Drop($"invalid or misplaced {payload.GetType().Name}");
                break;
        }
    }

    private void PressButton(PointerButton button, bool pressed)
    {
        // A release is sent even if this session did not press the button: harmless, and it
        // lets the viewer recover from a press that happened before control was on.
        if (Inject(() => _injector.Button(button, pressed)))
        {
            Track(_heldButtons, button, pressed);
        }
    }

    private void PressKey(KeyScanCode key, bool pressed)
    {
        if (Inject(() => _injector.Key(key, pressed)))
        {
            Track(_heldKeys, key, pressed);
        }
    }

    /// <summary>Types one chunk for <see cref="TextTyper"/>, if control is still on. False stops typing.</summary>
    private bool TypeChunk(string chunk)
    {
        lock (_gate)
        {
            return _enabled && Inject(() => _injector.Text(chunk));
        }
    }

    private void ReleaseHeld()
    {
        foreach (var key in _heldKeys)
        {
            Inject(() => _injector.Key(key, pressed: false));
        }

        foreach (var button in _heldButtons)
        {
            Inject(() => _injector.Button(button, pressed: false));
        }

        _heldKeys.Clear();
        _heldButtons.Clear();
    }

    /// <summary>Runs one injection. Logs when Windows starts and stops refusing input, not every refusal.</summary>
    private bool Inject(Action send)
    {
        try
        {
            send();
            if (_refused)
            {
                _refused = false;
                LogInputAccepted(_logger);
            }

            return true;
        }
        catch (Win32Exception exception)
        {
            if (!_refused)
            {
                _refused = true;
                LogInputRefused(_logger, exception.NativeErrorCode);
            }

            return false;
        }
    }

    private void Drop(string reason)
    {
        if (_reportedDrops.Count < MaxReportedDrops && _reportedDrops.Add(reason))
        {
            LogDropped(_logger, reason);
        }
    }

    private static void Track<T>(HashSet<T> held, T item, bool pressed)
    {
        if (pressed)
        {
            held.Add(item);
        }
        else
        {
            held.Remove(item);
        }
    }

    private static PointerButton ToPointerButton(string button) => button switch
    {
        MouseButtons.Left => PointerButton.Left,
        MouseButtons.Middle => PointerButton.Middle,
        MouseButtons.Right => PointerButton.Right,
        MouseButtons.Back => PointerButton.Back,
        MouseButtons.Forward => PointerButton.Forward,
        _ => throw new UnreachableException($"IsValid let through the button '{button}'."),
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Remote control {State}")]
    private static partial void LogControl(ILogger logger, string state);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Input ignored: {Reason} (further cases of this are not logged)")]
    private static partial void LogDropped(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Windows refused remote input (error {ErrorCode}); a secure desktop such as UAC or the lock screen may be showing")]
    private static partial void LogInputRefused(ILogger logger, int errorCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "Windows accepts remote input again")]
    private static partial void LogInputAccepted(ILogger logger);
}
