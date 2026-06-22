using System.Globalization;
using AdsSymbolBrowser.Models;
using TwinCAT;
using TwinCAT.Ads;
using TwinCAT.Ads.TypeSystem;
using TwinCAT.TypeSystem;

namespace AdsSymbolBrowser.Services;

public sealed class AdsSymbolService : IDisposable
{
    private readonly Dictionary<string, ISymbol> _symbolsByPath = new(StringComparer.OrdinalIgnoreCase);
    private AdsClient? _client;
    private ISymbolLoader? _symbolLoader;

    public string? ConnectedAddress { get; private set; }

    public async Task ConnectAsync(string amsNetId, int port, CancellationToken cancellationToken)
    {
        Disconnect();

        var client = new AdsClient();

        if (string.IsNullOrWhiteSpace(amsNetId) ||
            string.Equals(amsNetId.Trim(), "local", StringComparison.OrdinalIgnoreCase))
        {
            await client.ConnectAsync(port, cancellationToken);
            ConnectedAddress = $"local:{port.ToString(CultureInfo.InvariantCulture)}";
        }
        else
        {
            await client.ConnectAsync(AmsNetId.Parse(amsNetId.Trim()), port, cancellationToken);
            ConnectedAddress = $"{amsNetId.Trim()}:{port.ToString(CultureInfo.InvariantCulture)}";
        }

        _client = client;
        _symbolLoader = SymbolLoaderFactory.Create(client, SymbolLoaderSettings.Default);
    }

    public async Task<IReadOnlyList<SymbolRow>> LoadSymbolsAsync(CancellationToken cancellationToken)
    {
        if (_symbolLoader is null)
        {
            throw new InvalidOperationException("Connect to an ADS target before loading symbols.");
        }

        var result = await _symbolLoader.GetSymbolsAsync(cancellationToken);
        if (result.Failed)
        {
            throw new InvalidOperationException($"ADS symbol load failed: {result.ErrorCode}");
        }

        _symbolsByPath.Clear();

        var rows = new List<SymbolRow>();
        var symbols = (IEnumerable<ISymbol>?)result.Symbols ?? Array.Empty<ISymbol>();
        foreach (var symbol in FlattenSymbols(symbols))
        {
            if (string.IsNullOrWhiteSpace(symbol.InstancePath))
            {
                continue;
            }

            _symbolsByPath[symbol.InstancePath] = symbol;
            rows.Add(new SymbolRow(
                symbol.InstanceName,
                symbol.InstancePath,
                symbol.TypeName,
                symbol.Category.ToString(),
                symbol.IsReadOnly ? "Read" : "Read/Write",
                symbol.Comment ?? string.Empty,
                symbol is IValueSymbol));
        }

        return rows
            .OrderBy(row => row.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<AdsValueSnapshot> ReadValueAsync(string symbolPath, CancellationToken cancellationToken)
    {
        if (!_symbolsByPath.TryGetValue(symbolPath, out var symbol))
        {
            throw new InvalidOperationException($"Symbol not found: {symbolPath}");
        }

        if (symbol is not IValueSymbol valueSymbol)
        {
            throw new InvalidOperationException($"Symbol does not expose a readable value: {symbolPath}");
        }

        var result = await valueSymbol.ReadValueAsync(cancellationToken);
        return new AdsValueSnapshot(
            result.Value,
            result.Succeeded ? "OK" : result.ErrorCode.ToString(),
            result.TimeStamp);
    }

    public void Disconnect()
    {
        _symbolsByPath.Clear();
        _symbolLoader = null;
        ConnectedAddress = null;
        _client?.Dispose();
        _client = null;
    }

    public void Dispose()
    {
        Disconnect();
    }

    private static IEnumerable<ISymbol> FlattenSymbols(IEnumerable<ISymbol> symbols)
    {
        foreach (var symbol in symbols)
        {
            yield return symbol;

            if (symbol.SubSymbols is null)
            {
                continue;
            }

            foreach (var child in FlattenSymbols(symbol.SubSymbols))
            {
                yield return child;
            }
        }
    }
}

public sealed record AdsValueSnapshot(
    object? Value,
    string Status,
    DateTimeOffset? Timestamp);
