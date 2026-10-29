namespace LGFirmwareExplorer.Models;

public sealed record ArchitectureModule(
    string Name,
    string Role,
    string Description,
    IReadOnlyList<string> SourceFiles);

public sealed record ProgramArchitecture(
    string SymbolFilePath,
    IReadOnlyList<ArchitectureModule> Modules)
{
    public int SourceFileCount => Modules.Sum(module => module.SourceFiles.Count);
}
