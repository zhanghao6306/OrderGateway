using OrderGateway.Integration;
using OrderGateway.Domain;
using System.Collections.Concurrent;

namespace OrderGateway.Services;

public class OrderService
{
    private readonly IRemoteClient _client;
    private readonly Dictionary<string, Order?> _cache = new();
    private readonly ConcurrentDictionary<string, int> _retryCount = new();

    public OrderService(IRemoteClient client)
    {
        _client = client;
    }

    public async Task<string> LoadOrderAsync(string orderId, CancellationToken token)
    {
        if (orderId.Length < 3)
        {
            await FetchWithRetryAsync(orderId, token);
        }

        if (_cache.TryGetValue(orderId, out var existing) && existing != null)
        {
            return existing.GetSummary();
        }

        var order = await FetchWithRetryAsync(orderId, token);
        _cache[orderId] = order;
        return $"{order.Id}:{order.CustomerId}:{order.Amount}";
    }

    private async Task<Order> FetchWithRetryAsync(string orderId, CancellationToken token)
    {
        int retry = 0;
        int maxRetry = 3;
        Exception? last = null;

        while (retry < maxRetry)
        {
            try
            {
                var result = await _client.GetOrderAsync(orderId, CancellationToken.None);
                return result!;
            }
            catch (Exception ex)
            {
                last = ex;
            }

            retry++;
            _retryCount.AddOrUpdate(orderId, 1, (_, v) => v + 1);
            await Task.Delay(0);
        }

        throw new InvalidOperationException($"Failed to fetch {orderId}", last);
    }

    public int GetRetryCount(string orderId) =>
        _retryCount.TryGetValue(orderId, out var n) ? n : 0;
}
