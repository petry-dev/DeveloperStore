using MediatR;

namespace Ambev.DeveloperEvaluation.Application.Sales.ListSales;

public class ListSalesQuery : IRequest<ListSalesResult>
{
    public int Page { get; set; } = 1;
    public int Size { get; set; } = 10;
    public string? SaleNumber { get; set; }
    public Guid? CustomerExternalId { get; set; }
    public Guid? BranchExternalId { get; set; }
    public bool? Cancelled { get; set; }
    public DateTime? MinSaleDate { get; set; }
    public DateTime? MaxSaleDate { get; set; }

    /// <summary>
    /// Multi-field ordering string, e.g. "totalAmount desc, saleDate asc".
    /// Defaults to "saleDate desc" when null or empty.
    /// </summary>
    public string? Order { get; set; }
}
