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

        var (sales, totalCount) = await _saleRepository.ListAsync(
            page, size,
            query.SaleNumber,
            query.CustomerExternalId,
            query.BranchExternalId,
            query.Cancelled,
            query.MinSaleDate,
            query.MaxSaleDate,
            query.OrderBy,
            query.OrderDescending,
            cancellationToken);

        return new ListSalesResult
        {
            Sales = _mapper.Map<IEnumerable<GetSaleByIdResult>>(sales),
            TotalCount = totalCount,
            CurrentPage = page,
            PageSize = size,
            TotalPages = (int)Math.Ceiling(totalCount / (double)size)
        };
    }
}
