using System;
using System.Collections.Generic;
using System.Text;

namespace Stocky.Core;

public class Candle
{
    public string Symbol { get; set; } = null!;
    public DateTime DateTime { get; set; }

    public double Open { get; set; }
    public double High { get; set; }
    public double Low { get; set; }
    public double Close { get; set; }
    public double Volume { get; set; }

    public Stock Stock { get; set; } = null!;

    public double? Sma50 { get; set; }
    public double? Sma200 { get; set; }
    public double? MacdA { get; set; }
    public double? MacdAsignal { get; set; }
    public double? MacdAhist { get; set; }
    public double? MacdB { get; set; }
    public double? MacdBsignal { get; set; }
    public double? MacdBhist { get; set; }
}
