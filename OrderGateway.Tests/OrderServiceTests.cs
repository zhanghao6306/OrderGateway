using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using OrderGateway.Integration;
using OrderGateway.Services;
using Xunit;


namespace OrderGateway.Tests;

public class OrderServiceTests
{
    private sealed class ControlledClient : IRemoteClient
    {
        private readonly Func<string, int, (bool timeout, bool nullReturn, bool nullField)> _plan;
        private int _count;

        public ControlledClient(Func<string, int, (bool, bool, bool)> plan)
        {
            _plan = plan;
        }

        public async Task<OrderGateway.Domain.Order?> GetOrderAsync(string orderId, CancellationToken token)
        {
            _count++;
            var (timeout, retNull, nullField) = _plan(orderId, _count);
            token.ThrowIfCancellationRequested();
            if (timeout) throw new TimeoutException("planned timeout");
            await Task.Delay(5, token);
            if (retNull) return null;

            return new OrderGateway.Domain.Order
            {
                Id = orderId,
                CustomerId = nullField ? null : "C777",
                Amount = 99m
            };
        }
    }

    [Fact(DisplayName = "Null orderId should throw ArgumentNullException")]
    public async Task NullOrderId()
    {
        var client = new ControlledClient((_, __) => (false, false, false));
        var svc = new OrderService(client);
        Func<Task> act = () => svc.LoadOrderAsync(null!, CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact(DisplayName = "Cancellation should be respected")]
    public async Task CancellationPropagation()
    {
        var client = new ControlledClient((_, __) => (false, false, false));
        var svc = new OrderService(client);
        using var cts = new CancellationTokenSource(50);
        Func<Task> act = () => svc.LoadOrderAsync("ORD-CANCEL", cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact(DisplayName = "Timeouts should not loop infinitely")]
    public async Task TimeoutBubblesUp()
    {
        var client = new ControlledClient((_, call) =>
        {
            if (call <= 2) return (true, false, false);
            return (false, false, false);
        });

        var svc = new OrderService(client);
        var summary = await svc.LoadOrderAsync("ORD-TIME", CancellationToken.None);
        summary.Should().Contain("ORD-TIME").And.Contain("C777");
        svc.GetRetryCount("ORD-TIME").Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact(DisplayName = "Null payload or null fields should be handled")]
    public async Task NullPayloadHandled()
    {
        var client = new ControlledClient((_, call) =>
        {
            return call switch
            {
                1 => (false, true, false),
                2 => (false, false, true),
                _ => (false, false, false)
            };
        });

        var svc = new OrderService(client);
        var result = await svc.LoadOrderAsync("ORD-NULL", CancellationToken.None);
        result.Should().Contain("ORD-NULL").And.Contain("N/A");
    }
}
