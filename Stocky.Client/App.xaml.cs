using Stocky.Client;
using System.Windows;

namespace Stocky.Client;

public partial class App : Application
{
    public static StockyHubClient? Hub { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Hub = new StockyHubClient();

        try
        {
            await Hub.StartAsync();
        }
        catch
        {
            // Server unavailable — run client in offline mode
            Hub = null;
        }

        var window = new MainWindow();
        window.Show();
    }
}

