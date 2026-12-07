using System.IO;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public sealed class MarketPriceIndex
{
    public static readonly MarketPriceIndex Empty = new([], 0);

    private readonly Dictionary<string, decimal> _exact = new(StringComparer.Ordinal);
    private readonly Dictionary<string, decimal?> _ignoreCase = new(StringComparer.OrdinalIgnoreCase);

    public MarketPriceIndex(IEnumerable<KeyValuePair<string, decimal>> usdPrices, decimal eur)
    {
        foreach (var (name, usd) in usdPrices)
            if (MarketPrices.ToEur(usd, eur) is { } price)
                Add(name, price);
    }

    public int Count => _exact.Count;

    public decimal? Find(string marketHashName)
    {
        var key = marketHashName.Trim();
        if (_exact.TryGetValue(key, out var price)) return price;

        return _ignoreCase.TryGetValue(key, out var uniquePrice) ? uniquePrice : null;
    }

    private void Add(string name, decimal price)
    {
        var key = name.Trim();
        if (key.Length == 0 || !_exact.TryAdd(key, price)) return;

        _ignoreCase[key] = _ignoreCase.ContainsKey(key) ? null : price;
    }
}

public static class MarketPrices
{
    private const int MaxPriceEntries = 200_000;
    public const decimal MinPrice = 0.01m;
    public const decimal MaxPrice = 99_999_999.99m;

    public static decimal? Validate(decimal price) => price is >= MinPrice and <= MaxPrice ? price : null;

    public static decimal? Normalize(decimal price) => Validate(Math.Round(price, 2, MidpointRounding.ToEven));

    public static decimal? ToEur(decimal usd, decimal eur)
    {
        try
        {
            return Normalize(usd * eur);
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    public static async Task<List<KeyValuePair<string, decimal>>> ParseBuffAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using var document = await ReadFeedAsync(stream, cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException("Buff price list must be an object.");

        List<KeyValuePair<string, decimal>> prices = [];
        foreach (var entry in root.EnumerateObject())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.Value.ValueKind == JsonValueKind.Object &&
                entry.Value.TryGetProperty("starting_at", out var startingAt) && startingAt.ValueKind == JsonValueKind.Object &&
                TryGetPositiveNumber(startingAt, "price", out var price))
                AddPrice(prices, entry.Name, price);
        }

        return prices;
    }

    public static async Task<List<KeyValuePair<string, decimal>>> ParseCSFloatAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using var document = await ReadFeedAsync(stream, cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Array) throw new JsonException("CSFloat price list must be an array.");

        List<KeyValuePair<string, decimal>> prices = [];
        foreach (var item in root.EnumerateArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item.ValueKind == JsonValueKind.Object &&
                TryGetPositiveNumber(item, "min_price", out var minPriceCents) &&
                item.TryGetProperty("market_hash_name", out var name) && name.ValueKind == JsonValueKind.String && name.GetString() is { } marketHashName)
                AddPrice(prices, marketHashName, minPriceCents / 100m);
        }

        return prices;
    }

    public static async Task<decimal> ParseEurRateAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using var document = await ReadFeedAsync(stream, cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException();

        if (!root.TryGetProperty("data", out var rates) || rates.ValueKind != JsonValueKind.Object ||
            !TryGetPositiveNumber(rates, "eur", out var eur)) throw new MissingEurRateException();

        return eur;
    }

    private static async Task<JsonDocument> ReadFeedAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var limitedStream = new MarketFeedStream(stream);
        return await JsonDocument.ParseAsync(limitedStream, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static void AddPrice(List<KeyValuePair<string, decimal>> prices, string name, decimal price)
    {
        if (prices.Count == MaxPriceEntries) throw new JsonException();

        prices.Add(new(name, price));
    }

    private static bool TryGetPositiveNumber(JsonElement element, string propertyName, out decimal value)
    {
        value = 0;
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.Number &&
            property.TryGetDecimal(out value) && value > 0;
    }
}

internal sealed class MissingEurRateException : JsonException;

public sealed record ExternalMarketPrices(MarketPriceIndex CSFloat, MarketPriceIndex Buff)
{
    public static readonly ExternalMarketPrices Empty = new(MarketPriceIndex.Empty, MarketPriceIndex.Empty);

    public decimal? CSFloatPrice(string marketHashName) => CSFloat.Find(marketHashName);

    public decimal? BuffPrice(string marketHashName) => Buff.Find(marketHashName);
}
