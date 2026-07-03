namespace Ambev.DeveloperEvaluation.Domain.Entities;

/// <summary>
/// Immutable audit record written to MongoDB whenever a sale domain event occurs.
/// </summary>
public class SaleEventAudit
{
    public string EventType { get; set; } = string.Empty;
    public Guid SaleId { get; set; }
    public string SaleNumber { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
}
