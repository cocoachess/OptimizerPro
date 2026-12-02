using Avalonia;
using Avalonia.Headless;
using Avalonia.Logging;
using Avalonia.Styling;
using Avalonia.Threading;
using OptimizerPro.App;
using OptimizerPro.App.ViewModels;
using OptimizerPro.Core.Services;

namespace OptimizerPro.App.Headless;

/// <summary>
/// Development harness: boots the real application with headless Skia rendering, walks every
/// page once, saves a PNG per page and writes any XAML or binding warnings to a log. This is
/// how the UI is verified on machines without a display server.
/// </summary>
internal static class Program
{
    private static readonly List<string> Messages = new();

    private sealed class CollectingSink : ILogSink
    {
        public bool IsEnabled(LogEventLevel level, string area) => level >= LogEventLevel.Warning;

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
            Messages.Add($"[{level}] {area}: {messageTemplate}");

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues) =>
            Messages.Add($"[{level}] {area}: {messageTemplate} {string.Join(", ", propertyValues.Select(v => v?.ToString()))}");

        public void Log(LogEventLevel level, string area, object? source, Exception exception, string messageTemplate) =>
            Messages.Add($"[{level}] {area}: {messageTemplate} {exception.Message}");
    }

    private static int Main(string[] args)
    {
        var output = args.Length > 0 ? args[0] : Path.Combine(Environment.CurrentDirectory, "artifacts");
        Directory.CreateDirectory(output);

        Logger.Sink = new CollectingSink();

        AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .SetupWithoutStarting();

        var services = AppServices.Create();
        var viewModel = new MainViewModel(services);

        var window = new MainWindow { DataContext = viewModel, Width = 1140, Height = 760 };
        window.Show();
        viewModel.Start();

        var pages = new[]
        {
            ("dashboard", "Dashboard"),
            ("junk", "Junk files"),
            ("debloat", "Debloat"),
            ("startup", "Startup"),
            ("performance", "Performance"),
            ("storage", "Storage"),
            ("history", "History"),
            ("settings", "Settings"),
        };

        foreach (var (key, _) in pages)
        {
            viewModel.NavigateTo(key);
            Pump(4000);
            Capture(window, Path.Combine(output, $"{key}.png"));
        }

        // Render the same pages again in the dark theme so both palettes are verified.
        if (Application.Current != null)
        {
            Application.Current.RequestedThemeVariant = ThemeVariant.Dark;
            Pump(600);
            foreach (var key in new[] { "dashboard", "junk", "settings" })
            {
                viewModel.NavigateTo(key);
                Pump(1500);
                Capture(window, Path.Combine(output, $"{key}-dark.png"));
            }
        }

        File.WriteAllLines(Path.Combine(output, "ui-log.txt"), Messages);

        Console.WriteLine($"Captured {pages.Length} pages into {output}");
        foreach (var message in Messages.Take(40))
        {
            Console.WriteLine(message);
        }

        return 0;
    }

    private static void Pump(int milliseconds)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < deadline)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(15);
        }

        Dispatcher.UIThread.RunJobs();
    }

    private static void Capture(Avalonia.Controls.Window window, string path)
    {
        try
        {
            using var frame = window.CaptureRenderedFrame();
            frame?.Save(path);
        }
        catch (Exception ex)
        {
            Messages.Add("[capture] " + path + ": " + ex.Message);
        }
    }
}
