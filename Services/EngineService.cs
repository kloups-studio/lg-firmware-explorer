using System.Diagnostics;
using System.IO;

namespace LGFirmwareExplorer.Services;

public sealed record EngineRunOptions(
    string FirmwarePath,
    string OutputPath,
    bool VerifySignature,
    bool SignatureOnly,
    bool DisableAutoUnsquash);

public sealed class EngineService
{
    private static readonly string[] RequiredDependencies =
    [
        "cygwin1.dll",
        "cyggcc_s-seh-1.dll",
        "cygstdc++-6.dll",
        "cygcrypto-3.dll",
        "cygiconv-2.dll",
        "cygintl-8.dll",
        "cyglzo2-2.dll",
        "cygz.dll"
    ];

    public string EnginePath { get; }
    public IReadOnlyList<string> MissingComponents => GetMissingComponents();
    public bool IsAvailable => MissingComponents.Count == 0;

    public EngineService()
    {
        EnginePath = Path.Combine(AppContext.BaseDirectory, "Engine", "epk2extract.exe");
    }

    private IReadOnlyList<string> GetMissingComponents()
    {
        var directory = Path.GetDirectoryName(EnginePath)!;
        var missing = RequiredDependencies
            .Where(name => !File.Exists(Path.Combine(directory, name)))
            .ToList();
        if (!File.Exists(EnginePath))
            missing.Insert(0, "epk2extract.exe");
        return missing;
    }

    public async Task<int> RunAsync(
        EngineRunOptions options,
        Action<string> onLine,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(options.OutputPath);

        var startInfo = new ProcessStartInfo
        {
            FileName = EnginePath,
            WorkingDirectory = options.OutputPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true
        };

        startInfo.ArgumentList.Add("-c");
        if (options.SignatureOnly)
            startInfo.ArgumentList.Add("-S");
        else if (options.VerifySignature)
            startInfo.ArgumentList.Add("-s");
        if (options.DisableAutoUnsquash)
            startInfo.ArgumentList.Add("-n");
        startInfo.ArgumentList.Add(options.FirmwarePath);

        var engineDirectory = Path.GetDirectoryName(EnginePath)!;
        startInfo.Environment["PATH"] = engineDirectory + ";" + Environment.GetEnvironmentVariable("PATH");

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, args) => { if (args.Data is not null) onLine(args.Data); };
        process.ErrorDataReceived += (_, args) => { if (args.Data is not null) onLine("[erreur] " + args.Data); };

        if (!process.Start())
            throw new InvalidOperationException("Le moteur epk2extract n'a pas pu démarrer.");

        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var cancellationRegistration = cancellationToken.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch
            {
                // The process may already have stopped between the checks.
            }
        });

        await process.WaitForExitAsync(cancellationToken);
        return process.ExitCode;
    }
}
