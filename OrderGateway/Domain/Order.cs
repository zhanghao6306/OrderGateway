namespace OrderGateway.Domain;

public class Order
{
    public string? Id { get; set; }
    public string? CustomerId { get; set; }
    public decimal Amount { get; set; }

    public string GetSummary() => $"{Id ?? "N/A"}-{CustomerId ?? "N/A"}-{Amount}";
}
