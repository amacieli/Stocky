using Stocky.Client;
using System.Windows;

namespace Stocky.Client;

public partial class App : Application
{
    public static StockyHubClient Hub { get; private set; } = null!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Initialize the hub FIRST
        Hub = new StockyHubClient();
        await Hub.StartAsync();

        // Only now create the MainWindow
        var window = new MainWindow();
        window.Show();
    }
}
