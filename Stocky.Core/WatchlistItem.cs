using System;
using System.Collections.Generic;
using System.Text;

namespace Stocky.Core;

public class WatchlistItem
{
    public int Id { get; set; }
    public string Symbol { get; set; } = null!;
}
