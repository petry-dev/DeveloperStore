using Ambev.DeveloperEvaluation.Application.Sales.GetSaleById;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using AutoMapper;
using MediatR;

namespace Ambev.DeveloperEvaluation.Application.Sales.ListSales;

/// <summary>
/// Handler for processing ListSalesQuery requests
/// </summary>
public class ListSalesHandler : IRequestHandler<ListSalesQuery, ListSalesResult>
{
    private readonly ISaleRepository _saleRepository;
    private readonly IMapper _mapper;

    public ListSalesHandler(ISaleRepository saleRepository, IMapper mapper)
    {
        _saleRepository = saleRepository;
        _mapper = mapper;
    }

    public async Task<ListSalesResult> Handle(ListSalesQuery query, CancellationToken cancellationToken)
    {
        var size = Math.Clamp(query.Size, 1, 100);
        var page = Math.Max(query.Page, 1);
        var orderTerms = ParseOrder(query.Order);

        var (sales, totalCount) = await _saleRepository.ListAsync(
            page, size,
            query.SaleNumber,
            query.CustomerExternalId,
            query.BranchExternalId,
            query.Cancelled,
            query.MinSaleDate,
            query.MaxSaleDate,
            orderTerms,
            cancellationToken);

        return new ListSalesResult
        {
            Items = _mapper.Map<IEnumerable<GetSaleByIdResult>>(sales),
            TotalCount = totalCount,
            CurrentPage = page,
            PageSize = size
        };
    }

    /// <summary>
    /// Parses "_order" string like "totalAmount desc, saleDate asc" into ordered pairs.
    /// Missing direction defaults to ascending. Empty string defaults to "saleDate desc".
    /// </summary>
    private static IReadOnlyList<(string Field, bool Descending)> ParseOrder(string? order)
    {
        if (string.IsNullOrWhiteSpace(order))
            return [("saleDate", true)];

        return order
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(term =>
            {
                var parts = term.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var field = parts[0];
                var desc = parts.Length > 1 && parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase);
                return (field, desc);
            })
            .ToList()
            .AsReadOnly();
    }
}
