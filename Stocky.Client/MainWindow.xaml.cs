using Microsoft.AspNetCore.SignalR;
using OpenTK.Graphics.OpenGL;
using ScottPlot;
using ScottPlot.WPF;
using Stocky.Client.Properties;
using Stocky.Core;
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
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Stocky.Client;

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

    private double[] _lows = Array.Empty<double>();
    private double[] _highs = Array.Empty<double>();

    public MainWindow()
    {
        InitializeComponent();

        Watchlist.ItemsSource = _symbols;

        try
        {
            Width = Properties.Settings.Default.WindowWidth;
            Height = Properties.Settings.Default.WindowHeight;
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

        _plotCandles.RenderManager.RenderFinished += (s, e) => SyncFromCandles(s!, EventArgs.Empty);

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

    public static void AutoScaleCandlesY(ScottPlot.Plot plot, double[] xs, double[] lows, double[] highs, double[] sma50, double[] sma200)
    {
        var limits = plot.Axes.GetLimits();
        double xMin = limits.Left;
        double xMax = limits.Right;

        int start = Array.FindIndex(xs, x => x >= xMin);
        int end = Array.FindLastIndex(xs, x => x <= xMax);

        if (start < 0 || end < 0 || end <= start)
            return;

        // Slice visible ranges
        var lowsSlice = lows[start..(end + 1)].Where(v => !double.IsNaN(v));
        var highsSlice = highs[start..(end + 1)].Where(v => !double.IsNaN(v));
        var sma50Slice = sma50[start..(end + 1)].Where(v => !double.IsNaN(v));
        var sma200Slice = sma200[start..(end + 1)].Where(v => !double.IsNaN(v));

        // Combine all visible values
        var allValues = lowsSlice
            .Concat(highsSlice)
            .Concat(sma50Slice)
            .Concat(sma200Slice)
            .ToArray();

        if (allValues.Length == 0)
            return;

        double yMin = allValues.Min();
        double yMax = allValues.Max();

        if (yMax == yMin)
        {
            yMax += 1;
            yMin -= 1;
        }

        double padding = (yMax - yMin) * 0.05;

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
            

            // Add to database watchlist if missing
            try 
            { 
                await App.Hub.RequestUpdate(symbol);
                Watchlist.SelectedItem = symbol;

                // Add to in-memory list
                _symbols.Add(symbol);

                // Sort alphabetically
                var sorted = _symbols.OrderBy(s => s).ToList();
                _symbols.Clear();

                foreach (var s in sorted)
                    _symbols.Add(s);

                await LoadChartsForSymbol(symbol);
            } 
            catch (HubException ex) 
            { 
                ShowToast(ex.Message); 
            } 
            catch (Exception ex) 
            { 
                ShowToast("Unexpected error: " + ex.Message); 
            }
        }

        TickerInput.Text = "";
    }

    public void ShowToast(string message, int durationMs = 3000)
    {
        var toast = new Toast(message);
        ToastHost.Children.Add(toast);

        // animate fade-in
        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200));
        toast.BeginAnimation(OpacityProperty, fadeIn);

        // schedule fade-out + removal
        Task.Delay(durationMs).ContinueWith(_ =>
        {
            Dispatcher.Invoke(() =>
            {
                var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300));
                fadeOut.Completed += (s, e) => ToastHost.Children.Remove(toast);
                toast.BeginAnimation(OpacityProperty, fadeOut);
            });
        });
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

                db.SaveChanges();
            }
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        Properties.Settings.Default.WindowWidth = Width;
        Properties.Settings.Default.WindowHeight = Height;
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

    public async Task LoadChartsForSymbol(string symbol)
    {
        _syncing = true; // <--- prevent sync events from firing
        int lookback = 100;

        // Clear old plots
        _plotCandles.Clear();
        _plotMacdFast.Clear();
        _plotMacdSlow.Clear();

        using var db = new AppDbContext();
        var candles = db.Candles
            .Where(c => c.Symbol == symbol)
            .OrderBy(c => c.DateTime)
            .ToList();

        if (candles.Count == 0)
        { 
            _syncing = false;
            return;
        }

        _lows = candles.Select(c => c.Low).ToArray();
        _highs = candles.Select(c => c.High).ToArray();

        // Convert to arrays
        double[] closes = candles.Select(c => c.Close).ToArray();
        _xs = candles.Select(c => c.DateTime.ToOADate()).ToArray();
        DateTime[] times = candles.Select(c => c.DateTime).ToArray();
        double[] volumes = candles.Select(c => (double)c.Volume).ToArray();

        // ============================
        //  CANDLESTICKS + SMA + VOLUME
        // ============================

        // 1. Candlesticks
        var ohlcs = candles.Select(c => new ScottPlot.OHLC(
            open: c.Open,
            high: c.High,
            low: c.Low,
            close: c.Close,
            start: c.DateTime,
            span: TimeSpan.FromDays(1)
        )).ToList();

        var candlePlot = _plotCandles.Add.Candlestick(ohlcs);

        // 2. SMAs
        sma50 = candles.Select(c => c.Sma50 ?? double.NaN).ToArray();
        sma200 = candles.Select(c => c.Sma200 ?? double.NaN).ToArray();

        var sma_50 = _plotCandles.Add.Scatter(_xs, sma50, ScottPlot.Colors.Gold);
        sma_50.LineWidth = 2;
        sma_50.MarkerSize = 0;

        var sma_200 = _plotCandles.Add.Scatter(_xs, sma200, ScottPlot.Colors.Red);
        sma_200.LineWidth = 4;
        sma_200.MarkerSize = 0;

        // 3. Compute candle Y-range BEFORE adding volume
        var last50 = candles.TakeLast(lookback).ToList();
        double yMin = last50.Min(c => c.Low);
        double yMax = last50.Max(c => c.High);
        double padding = (yMax - yMin) * 0.05;

        // 4. Volume scaling (15% of candle height)
        double candleMin = yMin - padding;
        double candleRange = (yMax + padding) - candleMin;

        double maxVolume = volumes.Max();
        double volumeScale = candleRange * 0.75 / maxVolume;

        // 5. Build volume bars (dimmed, no outline)
        var volumeBars = new List<ScottPlot.Bar>();

        for (int i = 0; i < volumes.Length; i++)
        {
            double scaled = candleMin + volumes[i] * volumeScale;

            volumeBars.Add(new ScottPlot.Bar
            {
                Position = _xs[i],
                Value = scaled,
                FillColor = ScottPlot.Colors.Gray.WithAlpha(0.3),
                LineWidth = 0
            });
        }

        // 6. Add volume bars *after* candles and SMAs so they appear on top
        _plotCandles.Add.Bars(volumeBars);

        // ============================
        //  MACD A (12, 26, 9)
        // ============================

        _macdA_line = candles.Select(c => c.MacdA ?? double.NaN).ToArray();
        _macdA_signal = candles.Select(c => c.MacdAsignal ?? double.NaN).ToArray();
        _macdA_hist = candles.Select(c => c.MacdAhist ?? double.NaN).ToArray();

        // Lines
        var macdLineFast = _plotMacdFast.Add.Scatter(_xs, _macdA_line, ScottPlot.Colors.Cyan);
        var macdSignalFast = _plotMacdFast.Add.Scatter(_xs, _macdA_signal, ScottPlot.Colors.Orange);
        macdLineFast.MarkerSize = 0;
        macdSignalFast.MarkerSize = 0;

        // Histogram bars
        var barsA = new List<ScottPlot.Bar>();
        for (int i = 0; i < _macdA_hist.Length; i++)
        {
            barsA.Add(new ScottPlot.Bar
            {
                Position = _xs[i],
                Value = _macdA_hist[i],
                FillColor = _macdA_hist[i] >= 0 ? ScottPlot.Colors.Green : ScottPlot.Colors.Red,
                LineWidth = 0
            });
        }
        _plotMacdFast.Add.Bars(barsA);


        // ============================
        //  MACD B (60, 130, 45)
        // ============================

        _macdB_line = candles.Select(c => c.MacdB ?? double.NaN).ToArray();
        _macdB_signal = candles.Select(c => c.MacdBsignal ?? double.NaN).ToArray();
        _macdB_hist = candles.Select(c => c.MacdBhist ?? double.NaN).ToArray();

        // Lines
        var macdLineSlow = _plotMacdSlow.Add.Scatter(_xs, _macdB_line, ScottPlot.Colors.Cyan);
        var macdSignalSlow = _plotMacdSlow.Add.Scatter(_xs, _macdB_signal, ScottPlot.Colors.Orange);
        macdLineSlow.MarkerSize = 0;
        macdSignalSlow.MarkerSize = 0;

        // Histogram bars
        var barsB = new List<ScottPlot.Bar>();
        for (int i = 0; i < _macdB_hist.Length; i++)
        {
            barsB.Add(new ScottPlot.Bar
            {
                Position = _xs[i],
                Value = _macdB_hist[i],
                FillColor = _macdB_hist[i] >= 0 ? ScottPlot.Colors.Green : ScottPlot.Colors.Red,
                LineWidth = 0
            });
        }
        _plotMacdSlow.Add.Bars(barsB);


        // 7. Apply Y-limits AFTER volume is added
        _plotCandles.Axes.SetLimitsY(yMin - padding, yMax + padding);

        _plotCandles.Axes.DateTimeTicksBottom();
        _plotMacdFast.Axes.DateTimeTicksBottom();
        _plotMacdSlow.Axes.DateTimeTicksBottom();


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

        AutoScaleCandlesY(_plotCandles, _xs, _lows, _highs, sma50, sma200); 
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

        AutoScaleCandlesY(_plotCandles, _xs, _lows, _highs, sma50, sma200);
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

        AutoScaleCandlesY(_plotCandles, _xs, _lows, _highs, sma50, sma200);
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



    public static void AutoScaleMacdY(
    ScottPlot.Plot plot,
    double[] xs,
    double[] macd,
    double[] signal,
    double[] hist)
    {
        // No data yet
        if (xs == null || xs.Length == 0)
            return;

        var limits = plot.Axes.GetLimits();

        double xMin = limits.Left;
        double xMax = limits.Right;

        // Find visible indices
        int start = Array.FindIndex(xs, x => x >= xMin);
        int end = Array.FindLastIndex(xs, x => x <= xMax);

        // SAFETY: invalid ranges
        if (start < 0 || end < 0 || end < start)
            return;

        // SAFETY: clamp end
        if (end >= xs.Length)
            end = xs.Length - 1;

        // SAFETY: clamp start
        if (start < 0)
            start = 0;

        // SAFETY: ensure slice is valid
        if (start >= xs.Length)
            return;

        // Slice safely
        int length = (end - start) + 1;
        if (length <= 0)
            return;

        var values = macd.Skip(start).Take(length)
            .Concat(signal.Skip(start).Take(length))
            .Concat(hist.Skip(start).Take(length))
            .Where(v => !double.IsNaN(v))
            .ToArray();

        if (values.Length == 0)
            return;

        double yMin = values.Min();
        double yMax = values.Max();

        if (yMax == yMin)
        {
            yMax += 1;
            yMin -= 1;
        }

        double padding = (yMax - yMin) * 0.10;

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

            double ParseSafe(string? s) => double.TryParse(s, out var v) ? v : double.NaN;

            var o = ParseSafe(day.Value.GetProperty("1. open").GetString());
            var h = ParseSafe(day.Value.GetProperty("2. high").GetString());
            var l = ParseSafe(day.Value.GetProperty("3. low").GetString());
            var c = ParseSafe(day.Value.GetProperty("4. close").GetString());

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