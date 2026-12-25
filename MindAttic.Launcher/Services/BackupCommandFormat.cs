namespace MindAttic.Launcher.Services;

/// <summary>Byte formatting shared by the backup services and the backup command.</summary>
public static class BackupCommandFormat
{
    public static string Bytes(long bytes) =>
        bytes switch
        {
            < 1024L => $"{bytes} B",
            < 1024L * 1024 => $"{bytes / 1024.0:F2} KB",
            < 1024L * 1024 * 1024 => $"{bytes / (1024.0 * 1024):F2} MB",
            _ => $"{bytes / (1024.0 * 1024 * 1024):F2} GB"
        };
}
