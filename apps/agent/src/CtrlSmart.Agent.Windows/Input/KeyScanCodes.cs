using System.Collections.Frozen;

namespace CtrlSmart.Agent.Windows.Input;

/// <summary>A key as <c>SendInput</c> takes it: a set-1 scan code and whether it has the E0 prefix.</summary>
/// <param name="Code">The scan code without its prefix.</param>
/// <param name="Extended">True for keys sent with <c>KEYEVENTF_EXTENDEDKEY</c> (the E0 prefix).</param>
public readonly record struct KeyScanCode(ushort Code, bool Extended);

/// <summary>
/// <c>KeyboardEvent.code</c> → scan code (ADR-0009). Codes name physical keys, so the endpoint's
/// own keyboard layout decides the character. Values follow the W3C UI Events code tables and
/// Chromium's DOM code mapping for Windows.
/// </summary>
public static class KeyScanCodes
{
    private static readonly FrozenDictionary<string, KeyScanCode> Codes = Build();

    /// <summary>Finds the scan code for <paramref name="code"/>; false for keys the table lacks.</summary>
    public static bool TryGet(string code, out KeyScanCode scanCode) => Codes.TryGetValue(code, out scanCode);

    private static FrozenDictionary<string, KeyScanCode> Build()
    {
        var codes = new Dictionary<string, KeyScanCode>(StringComparer.Ordinal);
        AddRange(codes, "Key", "QWERTYUIOP", 0x10);
        AddRange(codes, "Key", "ASDFGHJKL", 0x1E);
        AddRange(codes, "Key", "ZXCVBNM", 0x2C);
        AddRange(codes, "Digit", "1234567890", 0x02);
        AddRange(codes, "F", 1, 10, 0x3B);
        AddRange(codes, "F", 13, 23, 0x64);
        Add(codes, 0x00, ("F11", 0x57), ("F12", 0x58), ("F24", 0x76));
        Add(codes, 0x00,
            ("Escape", 0x01), ("Minus", 0x0C), ("Equal", 0x0D), ("Backspace", 0x0E), ("Tab", 0x0F),
            ("BracketLeft", 0x1A), ("BracketRight", 0x1B), ("Enter", 0x1C), ("Semicolon", 0x27), ("Quote", 0x28),
            ("Backquote", 0x29), ("Backslash", 0x2B), ("Comma", 0x33), ("Period", 0x34), ("Slash", 0x35),
            ("Space", 0x39), ("CapsLock", 0x3A), ("ScrollLock", 0x46), ("Pause", 0x45),
            ("IntlBackslash", 0x56), ("IntlRo", 0x73), ("IntlYen", 0x7D),
            ("KanaMode", 0x70), ("Lang2", 0x71), ("Lang1", 0x72), ("Convert", 0x79), ("NonConvert", 0x7B));
        Add(codes, 0x00,
            ("ControlLeft", 0x1D), ("ShiftLeft", 0x2A), ("ShiftRight", 0x36), ("AltLeft", 0x38));
        Add(codes, 0xE0,
            ("ControlRight", 0x1D), ("AltRight", 0x38), ("MetaLeft", 0x5B), ("MetaRight", 0x5C),
            ("OSLeft", 0x5B), ("OSRight", 0x5C), ("ContextMenu", 0x5D), ("PrintScreen", 0x37));
        Add(codes, 0xE0,
            ("Insert", 0x52), ("Delete", 0x53), ("Home", 0x47), ("End", 0x4F), ("PageUp", 0x49), ("PageDown", 0x51),
            ("ArrowUp", 0x48), ("ArrowDown", 0x50), ("ArrowLeft", 0x4B), ("ArrowRight", 0x4D));
        Add(codes, 0x00,
            ("Numpad7", 0x47), ("Numpad8", 0x48), ("Numpad9", 0x49), ("NumpadSubtract", 0x4A),
            ("Numpad4", 0x4B), ("Numpad5", 0x4C), ("Numpad6", 0x4D), ("NumpadAdd", 0x4E),
            ("Numpad1", 0x4F), ("Numpad2", 0x50), ("Numpad3", 0x51), ("Numpad0", 0x52), ("NumpadDecimal", 0x53),
            ("NumpadMultiply", 0x37), ("NumpadEqual", 0x59), ("NumpadComma", 0x7E));
        Add(codes, 0xE0, ("NumLock", 0x45), ("NumpadDivide", 0x35), ("NumpadEnter", 0x1C));
        Add(codes, 0xE0,
            ("AudioVolumeMute", 0x20), ("AudioVolumeDown", 0x2E), ("AudioVolumeUp", 0x30),
            ("MediaTrackPrevious", 0x10), ("MediaTrackNext", 0x19), ("MediaPlayPause", 0x22), ("MediaStop", 0x24));
        return codes.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>Letters or digits whose keys sit side by side: consecutive scan codes from <paramref name="first"/>.</summary>
    private static void AddRange(Dictionary<string, KeyScanCode> codes, string prefix, string keys, ushort first)
    {
        for (var index = 0; index < keys.Length; index++)
        {
            codes.Add($"{prefix}{keys[index]}", new KeyScanCode((ushort)(first + index), Extended: false));
        }
    }

    /// <summary>Numbered keys (F1–F10, F13–F23) with consecutive scan codes from <paramref name="first"/>.</summary>
    private static void AddRange(Dictionary<string, KeyScanCode> codes, string prefix, int from, int to, ushort first)
    {
        for (var number = from; number <= to; number++)
        {
            codes.Add($"{prefix}{number}", new KeyScanCode((ushort)(first + number - from), Extended: false));
        }
    }

    private static void Add(Dictionary<string, KeyScanCode> codes, int prefix, params (string Code, ushort ScanCode)[] keys)
    {
        foreach (var (code, scanCode) in keys)
        {
            codes.Add(code, new KeyScanCode(scanCode, Extended: prefix == 0xE0));
        }
    }
}
