using System.Diagnostics;
using WorktreeReviewTool.Models;

namespace WorktreeReviewTool.Services;

public static class ProcessRunner
{
    public static ProcessResult Run(string fileName, string workingDirectory, params string[] arguments)
    {
        var psi = CreateProcessStartInfo(fileName, workingDirectory, arguments);
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.Environment["GIT_TERMINAL_PROMPT"] = "0";

        using var process = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start process: {fileName}");
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        process.WaitForExit();

        return new ProcessResult(process.ExitCode, stdoutTask.GetAwaiter().GetResult(), stderrTask.GetAwaiter().GetResult());
    }

    public static void StartDetached(string fileName, string workingDirectory, params string[] arguments)
    {
        var psi = CreateProcessStartInfo(fileName, workingDirectory, arguments);
        Process.Start(psi);
    }

    public static void StartInNewConsole(string fileName, string workingDirectory, params string[] arguments)
    {
        var psi = CreateProcessStartInfo(fileName, workingDirectory, arguments);
        psi.CreateNoWindow = false;
        Process.Start(psi);
    }

    private static ProcessStartInfo CreateProcessStartInfo(string fileName, string workingDirectory, params string[] arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var argument in arguments)
            psi.ArgumentList.Add(argument);

        return psi;
    }
}
