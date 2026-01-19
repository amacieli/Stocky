using OpenTK.Graphics.OpenGL;
using ScottPlot;
using ScottPlot.WPF;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Stocky
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<string> _symbols = new();
        private ScottPlot.Plot _plotCandles;
        private ScottPlot.Plot _plotMacdFast;
        private ScottPlot.Plot _plotMacdSlow;

        private double[] _xs = Array.Empty<double>();
        private double[] sma50 = Array.Empty<double>();
        private double[] sma200 = Array.Empty<double>();

        private double[] _macdA_line = Array.Empty<double>();
        private double[] _macdA_signal = Array.Empty<double>();
        private double[] _macdA_hist = Array.Empty<double>();

        private double[] _macdB_line = Array.Empty<double>();
        private double[] _macdB_signal = Array.Empty<double>();
        private double[] _macdB_hist = Array.Empty<double>();

        private double[] _lows;
        private double[] _highs;

        public MainWindow()
        {
            InitializeComponent();

            Watchlist.ItemsSource = _symbols;

            try
            {
                ColWatchlist.Width = new GridLength(Properties.Settings.Default.WatchlistWidth);
                RowCandles.Height = new GridLength(Properties.Settings.Default.RowCandles, GridUnitType.Star);
                RowMacdFast.Height = new GridLength(Properties.Settings.Default.RowMacdFast, GridUnitType.Star);
                RowMacdSlow.Height = new GridLength(Properties.Settings.Default.RowMacdSlow, GridUnitType.Star);
            }
            catch
            {
                // ignore invalid saved settings
            }

            _plotCandles = WpfPlotCandles.Plot;
            _plotMacdFast = WpfPlotMacdFast.Plot;
            _plotMacdSlow = WpfPlotMacdSlow.Plot;

            _plotCandles.RenderManager.RenderFinished += (s, e) => SyncFromCandles(s, EventArgs.Empty);

            // Load symbols already in the watchlist (from SQLite)
            using (var db = new AppDbContext())
            {
                var existing = db.Watchlist
                    .OrderBy(w => w.Symbol)
                    .Select(w => w.Symbol)
                    .ToList();

                foreach (var s in existing)
                {
                    _symbols.Add(s);
                }
            }
            
            // If there is at least one symbol, select it and draw its chart
            if (_symbols.Count > 0) 
            {
                Watchlist.SelectedItem = _symbols[0]; 
                _ = LoadChartsForSymbol(_symbols[0]); 
            }

        }

        public static void AutoScaleLastN_X(ScottPlot.Plot plot, DateTime[] times, int n)
        {
            int count = times.Length;
            int start = Math.Max(0, count - n);

            double xMin = times[start].ToOADate();
            double xMax = times[count - 1].ToOADate();

            // DO NOT read old Y limits here — they may be stale
            var limits = plot.Axes.GetLimits();

            plot.Axes.SetLimitsX(xMin, xMax); // X only
        }

        public static void AutoScaleCandlesY(ScottPlot.Plot plot, double[] xs, double[] lows, double[] highs)
        {
            // 1. Visible X-range
            var limits = plot.Axes.GetLimits();
            double xMin = limits.Left;
            double xMax = limits.Right;

            // 2. Visible indices
            int start = Array.FindIndex(xs, x => x >= xMin);
            int end = Array.FindLastIndex(xs, x => x <= xMax);

            if (start < 0 || end < 0 || end <= start)
                return;

            // 3. Slice visible highs/lows
            double yMin = lows[start..(end + 1)].Where(v => !double.IsNaN(v)).Min();
            double yMax = highs[start..(end + 1)].Where(v => !double.IsNaN(v)).Max();

            if (yMax == yMin)
            {
                yMax += 1;
                yMin -= 1;
            }

            double padding = (yMax - yMin) * 0.05;

            // 4. Apply Y-limits
            plot.Axes.SetLimitsY(yMin - padding, yMax + padding);
        }



        private bool _syncing = false;



        private async void TickerInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
                return;

            string symbol = TickerInput.Text.Trim().ToUpper();
            if (string.IsNullOrWhiteSpace(symbol))
                return;

            if (!_symbols.Contains(symbol))
            {
                // Add to in-memory list
                _symbols.Add(symbol);

                // Sort alphabetically
                var sorted = _symbols.OrderBy(s => s).ToList();
                _symbols.Clear();
                foreach (var s in sorted)
                    _symbols.Add(s);

                // Add to database watchlist if missing
                using (var db = new AppDbContext())
                {
                    bool exists = db.Watchlist.Any(w => w.Symbol == symbol);
                    if (!exists)
                    {
                        db.Watchlist.Add(new WatchlistItem { Symbol = symbol });
                        db.SaveChanges();
                    }
                }

                await LoadHistoryIncremental(symbol);

                Watchlist.SelectedItem = symbol;
                await LoadChartsForSymbol(symbol);
            }

            TickerInput.Text = "";
        }


        





        private void DeleteTicker_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string symbol)
            {
                // Remove from in-memory list
                _symbols.Remove(symbol);

                // Remove from database
                using (var db = new AppDbContext())
                {
                    // Remove from Watchlist table
                    var item = db.Watchlist.FirstOrDefault(w => w.Symbol == symbol);
                    if (item != null)
                        db.Watchlist.Remove(item);

                    // OPTIONAL: also delete candle history for this symbol
                    // Uncomment if you want a full purge:
                    //
                    // var candles = db.Candles.Where(c => c.Symbol == symbol);
                    // db.Candles.RemoveRange(candles);

                    db.SaveChanges();
                }
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            Properties.Settings.Default.WatchlistWidth = ColWatchlist.Width.Value;
            Properties.Settings.Default.RowCandles = RowCandles.Height.Value;
            Properties.Settings.Default.RowMacdFast = RowMacdFast.Height.Value;
            Properties.Settings.Default.RowMacdSlow = RowMacdSlow.Height.Value;

            Properties.Settings.Default.Save();
            base.OnClosing(e);
        }

        private async void Watchlist_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (Watchlist.SelectedItem is not string symbol)
                return;

            SelectedSymbolLabel.Text = $"Symbol: {symbol}";

            await LoadChartsForSymbol(symbol);
        }

        private async Task LoadChartsForSymbol(string symbol)
        {
            _syncing = true; // <--- prevent sync events from firing
            int lookback = 50;

            // Clear old plots
            _plotCandles.Clear();
            _plotMacdFast.Clear();
            _plotMacdSlow.Clear();

            using var db = new AppDbContext();
            var candles = db.Candles
                .Where(c => c.Symbol == symbol)
                .OrderBy(c => c.DateTime)
                .ToList();

            _lows = candles.Select(c => c.Low).ToArray();
            _highs = candles.Select(c => c.High).ToArray();

            // Convert to arrays
            double[] closes = candles.Select(c => c.Close).ToArray();
            _xs = candles.Select(c => c.DateTime.ToOADate()).ToArray();
            DateTime[] times = candles.Select(c => c.DateTime).ToArray();
            
            // ============================
            //  CANDLESTICKS + SMA50
            // ============================

            var ohlcs = candles.Select(c => new ScottPlot.OHLC(
                open: c.Open,
                high: c.High,
                low: c.Low,
                close: c.Close,
                start: c.DateTime,
                span: TimeSpan.FromDays(1)
            )).ToList();

            _plotCandles.Add.Candlestick(ohlcs);

            sma50 = candles.Select(c => c.Sma50 ?? double.NaN).ToArray();
            sma200 = candles.Select(c => c.Sma200 ?? double.NaN).ToArray();
            var sma = _plotCandles.Add.Scatter(_xs, sma50, ScottPlot.Colors.Gold);
            sma.LineWidth = 2;
            sma.MarkerSize = 0;

            // ============================
            //  MACD A (12, 26, 9)
            // ============================

            _macdA_line   = candles.Select(c => c.MacdA ?? double.NaN).ToArray();
            _macdA_signal = candles.Select(c => c.MacdAsignal ?? double.NaN).ToArray();
            _macdA_hist   = candles.Select(c => c.MacdAhist ?? double.NaN).ToArray();

            var macdLineFast = _plotMacdFast.Add.Scatter(_xs, _macdA_line, ScottPlot.Colors.Cyan);
            var macdSignalFast = _plotMacdFast.Add.Scatter(_xs, _macdA_signal, ScottPlot.Colors.Orange);
            macdLineFast.MarkerSize = 0;
            macdSignalFast.MarkerSize = 0;

            // ScottPlot v5 histogram (Bars)
            _plotMacdFast.Add.Bars(_xs, _macdA_hist);


            // ============================
            //  MACD B ( 60, 130, 45)
            // ============================

            _macdB_line = candles.Select(c => c.MacdB ?? double.NaN).ToArray();
            _macdB_signal = candles.Select(c => c.MacdBsignal ?? double.NaN).ToArray();
            _macdB_hist = candles.Select(c => c.MacdBhist ?? double.NaN).ToArray();

            var macdLineSlow = _plotMacdSlow.Add.Scatter(_xs, _macdB_line, ScottPlot.Colors.Cyan);
            var macdSignalSlow = _plotMacdSlow.Add.Scatter(_xs, _macdB_signal, ScottPlot.Colors.Orange);
            macdLineSlow.MarkerSize = 0;
            macdSignalSlow.MarkerSize = 0;

            // Correct v5 histogram
            _plotMacdSlow.Add.Bars(_xs, _macdB_hist);

            // 2. Apply DateTime ticks BEFORE autoscaling
            _plotCandles.Axes.DateTimeTicksBottom(); 
            _plotMacdFast.Axes.DateTimeTicksBottom(); 
            _plotMacdSlow.Axes.DateTimeTicksBottom();

            var last50 = candles.TakeLast(lookback).ToList(); 
            double yMin = last50.Min(c => c.Low); 
            double yMax = last50.Max(c => c.High); 
            double padding = (yMax - yMin) * 0.05; 
            _plotCandles.Axes.SetLimitsY(yMin - padding, yMax + padding);
            
            // 4. Apply X autoscale for last N bars
            AutoScaleLastN_X(_plotCandles, times, lookback); 
            AutoScaleLastN_X(_plotMacdFast, times, lookback); 
            AutoScaleLastN_X(_plotMacdSlow, times, lookback);

            WpfPlotCandles.Refresh(); 
            WpfPlotMacdFast.Refresh(); 
            WpfPlotMacdSlow.Refresh();

            _syncing = false; // <--- re-enable syncing
        }

        private void SyncFromCandles(object sender, EventArgs e)
        {
            if (_syncing) return;
            _syncing = true;

            var limits = _plotCandles.Axes.GetLimits();

            _plotMacdFast.Axes.SetLimitsX(limits.Left, limits.Right);
            _plotMacdSlow.Axes.SetLimitsX(limits.Left, limits.Right);

            AutoScaleCandlesY(_plotCandles, _xs, _lows, _highs); 
            AutoScaleMacdY(_plotMacdFast, _xs, _macdA_line, _macdA_signal, _macdA_hist);
            AutoScaleMacdY(_plotMacdSlow, _xs, _macdB_line, _macdB_signal, _macdB_hist);

            WpfPlotMacdFast.Refresh();
            WpfPlotMacdSlow.Refresh();

            _syncing = false;
        }

        private void SyncFromMacdFast(object sender, EventArgs e)
        {
            if (_syncing) return;
            _syncing = true;

            var limits = _plotMacdFast.Axes.GetLimits();

            _plotCandles.Axes.SetLimitsX(limits.Left, limits.Right);
            _plotMacdSlow.Axes.SetLimitsX(limits.Left, limits.Right);

            AutoScaleMacdY(_plotMacdFast, _xs, _macdA_line, _macdA_signal, _macdA_hist);
            AutoScaleMacdY(_plotMacdSlow, _xs, _macdB_line, _macdB_signal, _macdB_hist);

            WpfPlotCandles.Refresh();
            WpfPlotMacdSlow.Refresh();

            _syncing = false;
        }

        private void SyncFromMacdSlow(object sender, EventArgs e)
        {
            if (_syncing) return;
            _syncing = true;

            var limits = _plotMacdSlow.Axes.GetLimits();

            _plotCandles.Axes.SetLimitsX(limits.Left, limits.Right);
            _plotMacdFast.Axes.SetLimitsX(limits.Left, limits.Right);

            AutoScaleMacdY(_plotMacdFast, _xs, _macdA_line, _macdA_signal, _macdA_hist);
            AutoScaleMacdY(_plotMacdSlow, _xs, _macdB_line, _macdB_signal, _macdB_hist);

            WpfPlotCandles.Refresh();
            WpfPlotMacdFast.Refresh();

            _syncing = false;
        }

        public class TradingDayTickGenerator : ScottPlot.ITickGenerator
        {
            private readonly DateTime[] _times;

            public TradingDayTickGenerator(DateTime[] times)
            {
                _times = times;
                Ticks = Array.Empty<ScottPlot.Tick>();
                MaxTickCount = 500; // reasonable default
            }

            public ScottPlot.Tick[] Ticks { get; private set; }

            public int MaxTickCount { get; set; }

            public void Regenerate(
                ScottPlot.CoordinateRange range,
                ScottPlot.Edge edge,
                ScottPlot.PixelLength size,
                ScottPlot.Paint paint,
                ScottPlot.LabelStyle labelStyle)
            {
                int start = (int)Math.Max(0, Math.Floor(range.Min));
                int end = (int)Math.Min(_times.Length - 1, Math.Ceiling(range.Max));

                int count = end - start + 1;
                if (count > MaxTickCount)
                {
                    int step = (int)Math.Ceiling((double)count / MaxTickCount);
                    var ticks = new List<ScottPlot.Tick>();

                    for (int i = start; i <= end; i += step)
                    {
                        ticks.Add(new ScottPlot.Tick(
                            position: i,
                            label: _times[i].ToString("yyyy-MM-dd")
                        ));
                    }

                    Ticks = ticks.ToArray();
                    return;
                }

                var allTicks = new List<ScottPlot.Tick>();
                for (int i = start; i <= end; i++)
                {
                    allTicks.Add(new ScottPlot.Tick(
                        position: i,
                        label: _times[i].ToString("yyyy-MM-dd")
                    ));
                }

                Ticks = allTicks.ToArray();
            }
        }



        public static void AutoScaleMacdY(ScottPlot.Plot plot,
    double[] xs, double[] macd, double[] signal, double[] hist)
        {
            // 1. Get visible X-range
            var limits = plot.Axes.GetLimits();
            double xMin = limits.Left;
            double xMax = limits.Right;

            // 2. Find visible indices
            int start = Array.FindIndex(xs, x => x >= xMin);
            int end = Array.FindLastIndex(xs, x => x <= xMax);

            if (start < 0 || end < 0 || end <= start)
                return;

            // 3. Slice only visible values
            var values = macd[start..(end + 1)]
                .Concat(signal[start..(end + 1)])
                .Concat(hist[start..(end + 1)])
                .Where(v => !double.IsNaN(v))
                .ToArray();

            if (values.Length == 0)
                return;

            // 4. Compute Y-range
            double yMin = values.Min();
            double yMax = values.Max();

            if (yMax == yMin)
            {
                yMax += 1;
                yMin -= 1;
            }

            double padding = (yMax - yMin) * 0.10;

            // 5. Apply Y-limits
            plot.Axes.SetLimitsY(yMin - padding, yMax + padding);
        }







        
        public static List<ScottPlot.OHLC> ParseDaily(JsonDocument doc)
        {
            var candles = new List<ScottPlot.OHLC>();

            var root = doc.RootElement;
            var series = root.GetProperty("Time Series (Daily)");

            foreach (var day in series.EnumerateObject())
            {
                DateTime date = DateTime.Parse(day.Name);

                var o = double.Parse(day.Value.GetProperty("1. open").GetString());
                var h = double.Parse(day.Value.GetProperty("2. high").GetString());
                var l = double.Parse(day.Value.GetProperty("3. low").GetString());
                var c = double.Parse(day.Value.GetProperty("4. close").GetString());

                candles.Add(new ScottPlot.OHLC(
                    open: o,
                    high: h,
                    low: l,
                    close: c,
                    start: date,
                    span: TimeSpan.FromDays(1)
                ));
            }

            // Alpha Vantage returns newest → oldest, so reverse
            candles.Reverse();

            return candles;
        }

        private void TickerInput_GotFocus(object sender, RoutedEventArgs e)
        {
            if (TickerInput.Text == "Enter symbol...")
            {
                TickerInput.Text = "";
                TickerInput.Foreground = Brushes.Black;
            }
        }

        private void TickerInput_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TickerInput.Text))
            {
                TickerInput.Text = "Enter symbol...";
                TickerInput.Foreground = Brushes.Gray;
            }
        }


    }
}