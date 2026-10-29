using System.Text.Json;
using System.IO;
using LGFirmwareExplorer.Models;

namespace LGFirmwareExplorer.Services;

public sealed class HistoryService
{
    private readonly string _historyPath;
    private readonly JsonSerializerOptions _options = new() { WriteIndented = true };

    public HistoryService()
    {
        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LGFirmwareExplorer");
        Directory.CreateDirectory(appData);
        _historyPath = Path.Combine(appData, "history.json");
    }

    public async Task<List<HistoryEntry>> LoadAsync()
    {
        if (!File.Exists(_historyPath))
            return [];

        try
        {
            await using var stream = File.OpenRead(_historyPath);
            return await JsonSerializer.DeserializeAsync<List<HistoryEntry>>(stream, _options) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public async Task SaveAsync(IEnumerable<HistoryEntry> entries)
    {
        await using var stream = File.Create(_historyPath);
        await JsonSerializer.SerializeAsync(stream, entries.Take(100), _options);
    }
}
