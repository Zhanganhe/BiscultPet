using Microsoft.Win32;

namespace BiscuitPet.Desktop;

public sealed class StartupRegistration
{
    private const string DefaultRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string DefaultValueName = "BiscuitPet";
    private readonly string _runKeyPath;
    private readonly string _valueName;
    private readonly string _executablePath;

    public StartupRegistration(
        string? executablePath = null,
        string? runKeyPath = null,
        string? valueName = null)
    {
        _executablePath = executablePath
            ?? Environment.ProcessPath
            ?? throw new InvalidOperationException("Could not determine the executable path.");
        _runKeyPath = runKeyPath ?? DefaultRunKeyPath;
        _valueName = valueName ?? DefaultValueName;
    }

    public bool IsEnabled()
    {
        using var runKey = Registry.CurrentUser.OpenSubKey(_runKeyPath);
        var command = runKey?.GetValue(_valueName) as string;
        return string.Equals(command, GetCommandLine(), StringComparison.OrdinalIgnoreCase);
    }

    public void SetEnabled(bool enabled)
    {
        using var runKey = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: true);
        if (runKey is null)
        {
            if (!enabled)
            {
                return;
            }

            using var createdKey = Registry.CurrentUser.CreateSubKey(_runKeyPath)
                ?? throw new InvalidOperationException("Could not create the startup registry key.");
            createdKey.SetValue(_valueName, GetCommandLine(), RegistryValueKind.String);
            return;
        }

        if (enabled)
        {
            runKey.SetValue(_valueName, GetCommandLine(), RegistryValueKind.String);
        }
        else
        {
            runKey.DeleteValue(_valueName, throwOnMissingValue: false);
        }
    }

    private string GetCommandLine() => $"\"{_executablePath}\"";
}
