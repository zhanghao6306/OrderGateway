using OrderGateway.Integration;
using OrderGateway.Domain;
using System.Collections.Concurrent;

namespace OrderGateway.Services;

public class OrderService
{
    private readonly IRemoteClient _client;
    private readonly ConcurrentDictionary<string, Order?> _cache = new();
    private readonly ConcurrentDictionary<string, int> _retryCount = new();

    public OrderService(IRemoteClient client)
    {
        _client = client;
    }

    public async Task<string> LoadOrderAsync(string orderId, CancellationToken token)
    {
        if (string.IsNullOrEmpty(orderId))
        {
            throw new ArgumentNullException(nameof(orderId));
        }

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
        return $"{order.Id ?? "N/A"}:{order.CustomerId ?? "N/A"}:{order.Amount}";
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
                token.ThrowIfCancellationRequested();
                var result = await _client.GetOrderAsync(orderId, token);
                return result ?? throw new InvalidOperationException($"Remote client returned null for order {orderId}");
            }
            catch (OperationCanceledException ex)
            {
                // 取消异常立即终止，不重试
                throw;
            }
            catch (TimeoutException ex)
            {
                // 超时异常记录后重试
                last = ex;
            }
            catch (Exception ex)
            {
                // 其他异常记录后重试
                last = ex;
            }

            retry++;
            _retryCount.AddOrUpdate(orderId, 1, (_, v) => v + 1);
            await Task.Delay(0, token);
        }

        throw new InvalidOperationException($"Failed to fetch {orderId} after {maxRetry} retries", last);
    }

    public int GetRetryCount(string orderId) =>
        _retryCount.TryGetValue(orderId, out var n) ? n : 0;
}
