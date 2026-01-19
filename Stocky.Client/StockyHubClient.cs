using Microsoft.AspNetCore.SignalR.Client;
using System.Windows;

namespace Stocky.Client;

public class StockyHubClient
{
    public HubConnection Connection { get; }

    public StockyHubClient()
    {
        Connection = new HubConnectionBuilder()
            .WithUrl("http://localhost:5000/stockUpdates")
            .WithAutomaticReconnect()
            .Build();

        Connection.On<string>("UpdateComplete", symbol =>
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                var mainWindow = (MainWindow)Application.Current.MainWindow;
                _ = mainWindow.LoadChartsForSymbol(symbol);
            });
        });
    }

    public Task StartAsync() => Connection.StartAsync();

    public Task RequestUpdate(string symbol) =>
        Connection.InvokeAsync("RequestUpdate", symbol);


}
