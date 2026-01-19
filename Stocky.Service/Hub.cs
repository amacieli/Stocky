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

        // Quick validation: Yahoo returns 404 for invalid symbols
        if (!await YahooClient.SymbolExists(symbol))
            throw new HubException($"Symbol '{symbol}' is not recognized.");

        await _worker.HandleImmediateUpdate(symbol, Context.ConnectionId);
    }
}

