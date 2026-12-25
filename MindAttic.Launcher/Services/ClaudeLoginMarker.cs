using System.IO.Pipes;
using System.Text;

namespace MindAttic.Launcher.Services;

/// <summary>
/// Reads whether a Claude login "has a CLI right now" (M.LNCH-T53): a Launcher host pane from before M.LNCH-T267 holds
/// a single-instance named pipe for its login, whose mere existence is the marker. Nothing claims one any more
/// (M.LNCH-T269); the account picker (<see cref="ClaudeAccountCatalog"/>) still calls <see cref="IsBusy"/> so a login
/// such a pane runs under shows as busy.
/// </summary>
public static class ClaudeLoginMarker
{
    public const string PipeNamePrefix = "mindattic-login-";

    public static string PipeName(string configDir) => PipeNamePrefix + Slug(configDir);

    /// <summary>True when another process already holds <paramref name="configDir"/>'s marker pipe, i.e. a
    /// CLI is already running under that login.</summary>
    public static bool IsBusy(string configDir)
    {
        try
        {
            using var probe = new NamedPipeServerStream(PipeName(configDir), PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    /// <summary>A pipe-name-safe key for <paramref name="configDir"/>: "global" for "" (the global login),
    /// else the lowercased configDir with anything but letters/digits folded to '-'.</summary>
    private static string Slug(string configDir)
    {
        var key = string.IsNullOrWhiteSpace(configDir) ? "global" : configDir.Trim().ToLowerInvariant();
        var sb = new StringBuilder(key.Length);
        foreach (var c in key) sb.Append(char.IsLetterOrDigit(c) ? c : '-');
        return sb.ToString();
    }
}
