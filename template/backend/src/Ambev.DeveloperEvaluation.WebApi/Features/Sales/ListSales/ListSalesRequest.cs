using Microsoft.AspNetCore.Mvc;

namespace Ambev.DeveloperEvaluation.WebApi.Features.Sales.ListSales;

public class ListSalesRequest
{
    [FromQuery(Name = "_page")]
    public int Page { get; set; } = 1;

    [FromQuery(Name = "_size")]
    public int Size { get; set; } = 10;

    /// <summary>
    /// Exact match or wildcard: "ABC*" = starts with, "*Corp" = ends with, "*AB*" = contains.
    /// </summary>
    [FromQuery(Name = "saleNumber")]
    public string? SaleNumber { get; set; }

    [FromQuery(Name = "customerExternalId")]
    public Guid? CustomerExternalId { get; set; }

    [FromQuery(Name = "branchExternalId")]
    public Guid? BranchExternalId { get; set; }

    [FromQuery(Name = "cancelled")]
    public bool? Cancelled { get; set; }

    [FromQuery(Name = "_minSaleDate")]
    public DateTime? MinSaleDate { get; set; }

    [FromQuery(Name = "_maxSaleDate")]
    public DateTime? MaxSaleDate { get; set; }

    /// <summary>
    /// Multi-field ordering, e.g. "_order=totalAmount desc, saleDate asc".
    /// Defaults to "saleDate desc".
    /// </summary>
    [FromQuery(Name = "_order")]
    public string? Order { get; set; }
}
