using Microsoft.UI.Xaml;
using WebPi.App.Services;
using WebPi.App.ViewModels;

namespace WebPi.App;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    public static new App Current => (App)Application.Current;

    public AppSettings Settings { get; } = AppSettings.Load();

    public MainWindow? MainWindow { get; private set; }

    private ConvertViewModel? _convert;

    /// <summary>Lives for the whole session so the queue survives page navigation.</summary>
    public ConvertViewModel Convert => _convert ??= new ConvertViewModel(Settings);

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new MainWindow();
        MainWindow.Activate();

        // Files passed on the command line (e.g. "Open with Contwist") go straight into the queue.
        var files = Environment.GetCommandLineArgs().Skip(1).Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
        if (files.Count > 0)
        {
            _ = Convert.AddPathsAsync(files);
        }
    }

    private static void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        // Offline app: crashes are only ever written to a local log the user can choose to share.
        try
        {
            var folder = Path.Combine(AppSettings.DataFolder, "logs");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "crash.log"),
                $"[{DateTime.Now:u}] {e.Exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }
    }
}
