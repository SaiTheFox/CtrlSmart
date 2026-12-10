using CtrlSmart.Agent.Core.Ipc;

namespace CtrlSmart.Agent.Core.Tests.Ipc;

public sealed class HelperCommandLineTests
{
    private static readonly Guid SessionId = Guid.Parse("8a6e0804-2bd0-4672-b79d-d97027f9071a");

    [Fact]
    public void Format_ThenParse_RoundTrips()
    {
        var original = new HelperCommandLine("ctrlsmart-abc", SessionId, @"C:\Program Data\CtrlSmart\logs");

        var parsed = HelperCommandLine.Parse(SplitLikeWindows(original.Format()));

        Assert.Equal(original, parsed);
    }

    [Fact]
    public void Format_DirectoryWithTrailingBackslash_DoesNotEscapeTheQuote()
    {
        var formatted = new HelperCommandLine("p", SessionId, @"C:\logs\").Format();

        Assert.EndsWith("--log-dir \"C:\\logs\"", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_ValueWithQuote_Throws()
    {
        Assert.Throws<ArgumentException>(() => new HelperCommandLine("p\"", SessionId, @"C:\logs").Format());
    }

    [Theory]
    [InlineData("")]
    [InlineData("--pipe p --session-id 8a6e0804-2bd0-4672-b79d-d97027f9071a")]
    [InlineData("--pipe p --session-id not-a-guid --log-dir C:\\logs")]
    [InlineData("--pipe p --session-id 8a6e0804-2bd0-4672-b79d-d97027f9071a --log-dir relative\\logs")]
    [InlineData("--pipe p --session-id 8a6e0804-2bd0-4672-b79d-d97027f9071a --log-dir C:\\logs --extra x")]
    public void Parse_MissingOrMalformed_ReturnsNull(string args)
    {
        Assert.Null(HelperCommandLine.Parse(args.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
    }

    /// <summary>Enough of the Windows rules for these values: spaces split unless inside quotes.</summary>
    private static List<string> SplitLikeWindows(string commandLine)
    {
        var args = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        foreach (var character in commandLine)
        {
            if (character == '"')
            {
                quoted = !quoted;
            }
            else if (character == ' ' && !quoted)
            {
                args.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(character);
            }
        }

        args.Add(current.ToString());
        return args;
    }
}
