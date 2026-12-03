using System.Diagnostics;

internal static class WebSession
{
    private static readonly string[] TextBrowsers = ["lynx", "w3m", "links", "elinks"];

    public static void Open(string url)
    {
        if (OperatingSystem.IsLinux() && !HasDesktopSession())
        {
            OpenInTerminalBrowser(url);
            return;
        }

        if (OperatingSystem.IsLinux())
        {
            OpenWithDesktopLauncher(url);
            return;
        }

        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private static bool HasDesktopSession() =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY")) ||
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));

    private static void OpenWithDesktopLauncher(string url)
    {
        var startInfo = new ProcessStartInfo("xdg-open")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(url);

        try
        {
            using var launcher = Process.Start(startInfo);
            if (launcher is null)
            {
                Console.WriteLine("Could not start the desktop browser.");
                return;
            }

            // Reap xdg-open in the background so a slow desktop handler cannot block the menu.
            _ = ReapDesktopLauncherAsync(launcher);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Console.WriteLine("Could not start xdg-open. Install a desktop URL handler to open this link.");
        }
    }

    private static async Task ReapDesktopLauncherAsync(Process launcher)
    {
        using (launcher)
        {
            try
            {
                var stdout = launcher.StandardOutput.ReadToEndAsync();
                var stderr = launcher.StandardError.ReadToEndAsync();
                await Task.WhenAll(stdout, stderr, launcher.WaitForExitAsync());
            }
            catch (InvalidOperationException)
            {
                // The launcher may exit before its redirected streams are read.
            }
        }
    }

    private static void OpenInTerminalBrowser(string url)
    {
        var browser = FindOnPath(TextBrowsers);
        if (browser is null)
        {
            Console.WriteLine("No graphical desktop or text browser was found. Install lynx, w3m, links, or elinks.");
            return;
        }

        var startInfo = new ProcessStartInfo(browser)
        {
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add(url);

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                Console.WriteLine($"Could not start {Path.GetFileName(browser)}.");
                return;
            }

            // Keep the menu from reading keys until the TUI browser returns terminal control.
            process.WaitForExit();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Console.WriteLine($"Could not start {Path.GetFileName(browser)}: {ex.Message}");
        }
    }

    private static string? FindOnPath(IEnumerable<string> names)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
            return null;

        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        foreach (var name in names)
        {
            var candidate = Path.Combine(directory, name);
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }
}