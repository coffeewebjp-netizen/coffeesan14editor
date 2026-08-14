using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace San14OfficerTool.Setup;

internal static class Program
{
    private const string AppName = "San14 Officer Tool";
    private const string AppExeName = "San14OfficerTool.exe";
    private const string SetupExeName = "San14OfficerToolSetup.exe";
    private const string PayloadResourceName = "San14OfficerTool.payload.zip";

    [STAThread]
    private static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        try
        {
            if (args.Any(arg => string.Equals(arg, "/uninstall", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "--uninstall", StringComparison.OrdinalIgnoreCase)))
            {
                Uninstall();
                return 0;
            }

            Install();
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                $"{AppName} Setup",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
    }

    private static void Install()
    {
        var installDir = GetInstallDirectory();
        var tempZip = Path.Combine(Path.GetTempPath(), $"san14-officer-tool-payload-{Guid.NewGuid():N}.zip");

        Directory.CreateDirectory(installDir);
        ExtractPayloadResource(tempZip);

        try
        {
            ZipFile.ExtractToDirectory(tempZip, installDir, overwriteFiles: true);
        }
        finally
        {
            TryDeleteFile(tempZip);
        }

        var currentSetupPath = Environment.ProcessPath
            ?? Process.GetCurrentProcess().MainModule?.FileName
            ?? Path.Combine(AppContext.BaseDirectory, SetupExeName);
        var installedSetupPath = Path.Combine(installDir, SetupExeName);
        if (!Path.GetFullPath(currentSetupPath).Equals(Path.GetFullPath(installedSetupPath), StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(currentSetupPath, installedSetupPath, overwrite: true);
        }

        var appExePath = Path.Combine(installDir, AppExeName);
        if (!File.Exists(appExePath))
        {
            throw new FileNotFoundException($"{AppExeName} was not found in the extracted payload.", appExePath);
        }

        WriteInstallInfo(installDir);
        CreateShortcuts(installDir, appExePath, installedSetupPath);

        var launch = MessageBox.Show(
            $"{AppName} has been installed.\n\nInstall location:\n{installDir}\n\nLaunch now?",
            $"{AppName} Setup",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Information);

        if (launch == DialogResult.Yes)
        {
            Process.Start(new ProcessStartInfo(appExePath)
            {
                WorkingDirectory = installDir,
                UseShellExecute = true
            });
        }
    }

    private static void Uninstall()
    {
        var installDir = GetInstallDirectory();
        DeleteShortcuts();

        if (Directory.Exists(installDir))
        {
            StartDeferredDirectoryDelete(installDir);
        }

        MessageBox.Show(
            $"{AppName} has been uninstalled.",
            $"{AppName} Setup",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private static string GetInstallDirectory()
    {
        var programsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs");
        return Path.Combine(programsDir, "San14OfficerTool");
    }

    private static void ExtractPayloadResource(string destinationZip)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(PayloadResourceName)
            ?? throw new InvalidOperationException($"Embedded payload was not found: {PayloadResourceName}");
        using var file = File.Create(destinationZip);
        stream.CopyTo(file);
    }

    private static void CreateShortcuts(string installDir, string appExePath, string installedSetupPath)
    {
        var desktopShortcut = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            $"{AppName}.lnk");

        var startMenuDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            "Programs");

        Directory.CreateDirectory(startMenuDir);

        var startMenuShortcut = Path.Combine(startMenuDir, $"{AppName}.lnk");
        var uninstallShortcut = Path.Combine(startMenuDir, $"{AppName} Uninstall.lnk");

        CreateShortcut(desktopShortcut, appExePath, string.Empty, installDir, AppName, appExePath);
        CreateShortcut(startMenuShortcut, appExePath, string.Empty, installDir, AppName, appExePath);
        CreateShortcut(uninstallShortcut, installedSetupPath, "--uninstall", installDir, $"Uninstall {AppName}", installedSetupPath);
    }

    private static void DeleteShortcuts()
    {
        var paths = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"{AppName}.lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", $"{AppName}.lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", $"{AppName} Uninstall.lnk")
        };

        foreach (var path in paths)
        {
            TryDeleteFile(path);
        }
    }

    private static void CreateShortcut(
        string shortcutPath,
        string targetPath,
        string arguments,
        string workingDirectory,
        string description,
        string iconLocation)
    {
        Type? shellType = null;
        object? shell = null;
        object? shortcut = null;

        try
        {
            shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null)
            {
                throw new InvalidOperationException("WScript.Shell is not available on this Windows installation.");
            }

            shell = Activator.CreateInstance(shellType)
                ?? throw new InvalidOperationException("Failed to create WScript.Shell.");

            shortcut = shellType.InvokeMember(
                "CreateShortcut",
                BindingFlags.InvokeMethod,
                binder: null,
                target: shell,
                args: new object[] { shortcutPath })
                ?? throw new InvalidOperationException($"Failed to create shortcut: {shortcutPath}");

            var shortcutType = shortcut.GetType();
            shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
            shortcutType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments });
            shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDirectory });
            shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
            shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconLocation });
            shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, Array.Empty<object>());
        }
        finally
        {
            ReleaseComObject(shortcut);
            ReleaseComObject(shell);
        }
    }

    private static void WriteInstallInfo(string installDir)
    {
        var infoPath = Path.Combine(installDir, "INSTALL_INFO.txt");
        var text = new StringBuilder()
            .AppendLine(AppName)
            .AppendLine($"InstalledAtUtc={DateTime.UtcNow:O}")
            .AppendLine($"InstallDirectory={installDir}")
            .AppendLine()
            .AppendLine("Uninstall from the Start Menu shortcut, or run:")
            .AppendLine($"{Path.Combine(installDir, SetupExeName)} --uninstall")
            .ToString();

        File.WriteAllText(infoPath, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static void StartDeferredDirectoryDelete(string installDir)
    {
        var localPrograms = Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs"));
        var fullInstallDir = Path.GetFullPath(installDir);

        if (!fullInstallDir.StartsWith(localPrograms, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetFileName(fullInstallDir), "San14OfficerTool", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Refusing to delete unexpected install directory: {fullInstallDir}");
        }

        var scriptPath = Path.Combine(Path.GetTempPath(), $"uninstall-san14-officer-tool-{Guid.NewGuid():N}.cmd");
        var currentPid = Environment.ProcessId;
        var script = new StringBuilder()
            .AppendLine("@echo off")
            .AppendLine("setlocal")
            .AppendLine($"set PID={currentPid}")
            .AppendLine(":wait_for_setup")
            .AppendLine("tasklist /fi \"PID eq %PID%\" 2>nul | find \"%PID%\" >nul")
            .AppendLine("if not errorlevel 1 (")
            .AppendLine("  timeout /t 1 /nobreak >nul")
            .AppendLine("  goto wait_for_setup")
            .AppendLine(")")
            .AppendLine("timeout /t 1 /nobreak >nul")
            .Append("rmdir /s /q ")
            .AppendLine(QuoteForCmd(fullInstallDir))
            .Append("del /f /q ")
            .AppendLine(QuoteForCmd(scriptPath))
            .ToString();

        File.WriteAllText(scriptPath, script, Encoding.ASCII);
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{scriptPath}\"")
        {
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            UseShellExecute = false
        });
    }

    private static string QuoteForCmd(string value)
    {
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best effort cleanup.
        }
    }

    private static void ReleaseComObject(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            Marshal.FinalReleaseComObject(value);
        }
    }
}
