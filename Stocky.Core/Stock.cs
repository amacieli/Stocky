using System;
using System.Collections.Generic;
using System.Text;

namespace Stocky.Core;

public class Stock 
{ 
    public string Symbol { get; set; } = null!; 
    public DateTime LastUpdated { get; set; } 
    public List<Candle> Candles { get; set; } = new(); 
}
