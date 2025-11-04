using OrderGateway.Domain;

namespace OrderGateway.Integration;

public interface IRemoteClient
{
    Task<Order?> GetOrderAsync(string orderId, CancellationToken token);
}

public class HttpRemoteClient : IRemoteClient
{
    private readonly Random _rand = new();

    public async Task<Order?> GetOrderAsync(string orderId, CancellationToken token)
    {
        await Task.Delay(_rand.Next(30, 150));
        if (_rand.NextDouble() < 0.25)
            throw new TaskCanceledException("Simulated timeout");

        if (_rand.NextDouble() < 0.15)
            throw new OperationCanceledException("Simulated network cancel");

        if (_rand.NextDouble() < 0.1)
            return null;

        return new Order
        {
            Id = orderId,
            CustomerId = _rand.NextDouble() < 0.2 ? null : $"C{_rand.Next(100, 999)}",
            Amount = (decimal)(_rand.NextDouble() * 1000)
        };
    }
}
