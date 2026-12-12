using System.Collections.Frozen;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CtrlSmart.Agent.Protocol.Messages;

/*
 * Remote input over the session's data channel (ADR-0009). Mirrors packages/protocol
 * src/messages/input.ts. JSON reading only checks shapes; IsValid applies the same ranges as the
 * TypeScript schemas, and the helper ignores any message that fails it.
 */

/// <summary>Payload of <c>input.move</c>: the pointer position as a fraction of the shared screen.</summary>
/// <param name="X">0 (left edge) to 1 (right edge).</param>
/// <param name="Y">0 (top edge) to 1 (bottom edge).</param>
public sealed record InputMovePayload(double X, double Y)
{
    /// <summary>Both coordinates are on the screen.</summary>
    [JsonIgnore]
    public bool IsValid => X is >= 0 and <= 1 && Y is >= 0 and <= 1;
}

/// <summary>Payload of <c>input.button</c>: a press or release at the current position.</summary>
/// <param name="Button">One of <see cref="MouseButtons"/>.</param>
/// <param name="Pressed">True for press, false for release.</param>
public sealed record InputButtonPayload(string Button, bool Pressed)
{
    /// <summary>The button is one the protocol names.</summary>
    [JsonIgnore]
    public bool IsValid => MouseButtons.All.Contains(Button);
}

/// <summary>Payload of <c>input.wheel</c>, in Windows wheel units (120 per notch).</summary>
/// <param name="Dx">Positive scrolls right.</param>
/// <param name="Dy">Positive scrolls down, as the browser's <c>WheelEvent</c>.</param>
public sealed record InputWheelPayload(int Dx, int Dy)
{
    /// <summary>Largest amount in one message. Mirrors <c>MAX_WHEEL_UNITS</c>.</summary>
    public const int MaxUnits = 1200;

    /// <summary>Both amounts are within <see cref="MaxUnits"/>.</summary>
    [JsonIgnore]
    public bool IsValid => Math.Abs(Dx) <= MaxUnits && Math.Abs(Dy) <= MaxUnits;
}

/// <summary>Payload of <c>input.key</c>: one physical key, named by <c>KeyboardEvent.code</c>.</summary>
/// <param name="Code">For example <c>KeyA</c>, <c>ShiftLeft</c>, <c>ArrowUp</c>.</param>
/// <param name="Pressed">True for press, false for release.</param>
public sealed partial record InputKeyPayload(string Code, bool Pressed)
{
    /// <summary>The code has the shape of a <c>KeyboardEvent.code</c> value.</summary>
    [JsonIgnore]
    public bool IsValid => CodePattern().IsMatch(Code);

    [GeneratedRegex("^[A-Za-z0-9]{1,32}$", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}

/// <summary>Payload of <c>input.release</c>: release every key and button held for the viewer.</summary>
public sealed record InputReleasePayload;

/// <summary>
/// Payload of <c>input.text</c>: text to type as characters ("paste as keystrokes", ADR-0012).
/// Line breaks press Enter and tabs press Tab.
/// </summary>
/// <param name="Text">1 to <see cref="MaxLength"/> UTF-16 code units.</param>
public sealed record InputTextPayload(string Text)
{
    /// <summary>Longest text in one message. Mirrors <c>MAX_INPUT_TEXT_LENGTH</c>.</summary>
    public const int MaxLength = 4000;

    /// <summary>The text is not empty and not longer than <see cref="MaxLength"/>.</summary>
    [JsonIgnore]
    public bool IsValid => Text is { Length: > 0 and <= MaxLength };
}

/// <summary>Mouse button names. Mirrors <c>MOUSE_BUTTONS</c>.</summary>
public static class MouseButtons
{
    /// <summary>The primary button.</summary>
    public const string Left = "left";

    /// <summary>The wheel button.</summary>
    public const string Middle = "middle";

    /// <summary>The secondary button.</summary>
    public const string Right = "right";

    /// <summary>The first side button (browser back).</summary>
    public const string Back = "back";

    /// <summary>The second side button (browser forward).</summary>
    public const string Forward = "forward";

    /// <summary>Every name above.</summary>
    public static FrozenSet<string> All { get; } = new[] { Left, Middle, Right, Back, Forward }.ToFrozenSet(StringComparer.Ordinal);
}
