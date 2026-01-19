using System.Net.Http;
using System.Text.Json;

public class YahooClient
{
    private readonly HttpClient _http = new();

    public YahooClient()
    {
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
    }

    public async Task<JsonDocument> GetHistoryAsync(string symbol, DateTime start, DateTime end)
    {
        long period1 = new DateTimeOffset(start).ToUnixTimeSeconds();
        long period2 = new DateTimeOffset(end).ToUnixTimeSeconds();

        string url =
            $"https://query1.finance.yahoo.com/v8/finance/chart/{symbol}" +
            $"?interval=1d&period1={period1}&period2={period2}";

        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");

        string json = await http.GetStringAsync(url);
        return JsonDocument.Parse(json);
    }

}
