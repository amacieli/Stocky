using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.AspNetCore.SignalR;

namespace Stocky.Service;

public class StockUpdateHub : Hub
{
    private readonly Worker _worker;

    public StockUpdateHub(Worker worker)
    {
        _worker = worker;
    }

    public async Task RequestUpdate(string symbol)
    {
        if (string.IsNullOrWhiteSpace(symbol))
            throw new HubException("Symbol cannot be empty.");

        symbol = symbol.Trim().ToUpperInvariant();

        // Validate symbol before doing any heavy work
        if (!await YahooClient.SymbolExists(symbol))
            throw new HubException($"Symbol '{symbol}' is not recognized.");

        // Run the update in the background so the hub doesn't time out
        _ = Task.Run(async () =>
        {
            await _worker.HandleImmediateUpdate(symbol, Context.ConnectionId);
        });
    }
}

