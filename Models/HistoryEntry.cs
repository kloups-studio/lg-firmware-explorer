namespace LGFirmwareExplorer.Models;

public sealed class HistoryEntry
{
    public DateTime StartedAt { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string OutputPath { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int ExitCode { get; set; }

    public string DisplayDate => StartedAt.ToString("dd/MM/yyyy HH:mm");
}
