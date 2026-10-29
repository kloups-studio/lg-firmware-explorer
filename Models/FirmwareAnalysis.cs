namespace LGFirmwareExplorer.Models;

public sealed record FirmwareAnalysis(
    string RootPath,
    string Version,
    string OtaId,
    IReadOnlyList<AnalysisItem> Items,
    bool IsPartial)
{
    public int GreenCount => Items.Count(item => item.Level == ModificationLevel.Green);
    public int YellowCount => Items.Count(item => item.Level == ModificationLevel.Yellow);
    public int RedCount => Items.Count(item => item.Level == ModificationLevel.Red);
}

