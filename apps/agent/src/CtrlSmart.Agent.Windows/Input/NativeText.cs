using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace CtrlSmart.Agent.Windows.Input;

/// <summary>
/// Types text as characters, not keys (<c>KEYEVENTF_UNICODE</c>), so what arrives does not depend
/// on the keyboard layout (ADR-0012). Line feeds press Enter and tabs press Tab, because apps
/// treat those keys differently from the characters; other control characters are skipped.
/// </summary>
public static class NativeText
{
    private static readonly KeyScanCode Enter = new(0x1C, Extended: false);
    private static readonly KeyScanCode Tab = new(0x0F, Extended: false);

    /// <summary>Types <paramref name="text"/> in one <c>SendInput</c> call. Expects <c>\n</c> line breaks.</summary>
    /// <exception cref="Win32Exception">Windows refused the input.</exception>
    public static void Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var inputs = new List<INPUT>(text.Length * 2);
        foreach (var character in text)
        {
            switch (character)
            {
                case '\n':
                    AddKey(inputs, Enter);
                    break;
                case '\t':
                    AddKey(inputs, Tab);
                    break;
                case var control when char.IsControl(control):
                    break;
                default:
                    AddCharacter(inputs, character);
                    break;
            }
        }

        Send(CollectionsMarshal.AsSpan(inputs));
    }

    /// <summary>
    /// One UTF-16 code unit, pressed and released. A character outside the Basic Multilingual
    /// Plane arrives as its two surrogates in a row, which Windows combines.
    /// </summary>
    private static void AddCharacter(List<INPUT> inputs, char unit)
    {
        foreach (var flags in (ReadOnlySpan<KEYBD_EVENT_FLAGS>)[
                     KEYBD_EVENT_FLAGS.KEYEVENTF_UNICODE,
                     KEYBD_EVENT_FLAGS.KEYEVENTF_UNICODE | KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP])
        {
            inputs.Add(new INPUT
            {
                type = INPUT_TYPE.INPUT_KEYBOARD,
                Anonymous = { ki = new KEYBDINPUT { wScan = unit, dwFlags = flags } },
            });
        }
    }

    private static void AddKey(List<INPUT> inputs, KeyScanCode key)
    {
        foreach (var flags in (ReadOnlySpan<KEYBD_EVENT_FLAGS>)[
                     KEYBD_EVENT_FLAGS.KEYEVENTF_SCANCODE,
                     KEYBD_EVENT_FLAGS.KEYEVENTF_SCANCODE | KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP])
        {
            inputs.Add(new INPUT
            {
                type = INPUT_TYPE.INPUT_KEYBOARD,
                Anonymous = { ki = new KEYBDINPUT { wScan = key.Code, dwFlags = flags } },
            });
        }
    }

    private static unsafe void Send(ReadOnlySpan<INPUT> inputs)
    {
        if (inputs.IsEmpty)
        {
            return;
        }

        if (PInvoke.SendInput(inputs, sizeof(INPUT)) != inputs.Length)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "SendInput was refused.");
        }
    }
}
