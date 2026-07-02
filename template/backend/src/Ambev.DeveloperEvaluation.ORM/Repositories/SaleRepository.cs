using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ambev.DeveloperEvaluation.ORM.Repositories;

/// <summary>
/// Implementation of ISaleRepository using Entity Framework Core
/// </summary>
public class SaleRepository : ISaleRepository
{
    private readonly DefaultContext _context;
    private readonly ILogger<SaleRepository> _logger;

    /// <summary>
    /// Initializes a new instance of SaleRepository
    /// </summary>
    public SaleRepository(DefaultContext context, ILogger<SaleRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// Creates a new sale and dispatches queued domain events via structured logging
    /// </summary>
    public async Task<Sale> CreateAsync(Sale sale, CancellationToken cancellationToken = default)
    {
        await _context.Sales.AddAsync(sale, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        DispatchAndClearEvents(sale);
        return sale;
    }

    /// <summary>
    /// Retrieves a sale by its unique identifier, including all items
    /// </summary>
    public async Task<Sale?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Sales
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    /// <summary>
    /// Persists changes to an existing sale and dispatches queued domain events
    /// </summary>
    public async Task<Sale> UpdateAsync(Sale sale, CancellationToken cancellationToken = default)
    {
        _context.Sales.Update(sale);
        await _context.SaveChangesAsync(cancellationToken);
        DispatchAndClearEvents(sale);
        return sale;
    }

    /// <summary>
    /// Returns a filtered, sorted, and paginated list of sales
    /// </summary>
    public async Task<(IEnumerable<Sale> Sales, int TotalCount)> ListAsync(
        int page,
        int size,
        string? saleNumber = null,
        Guid? customerExternalId = null,
        Guid? branchExternalId = null,
        bool? cancelled = null,
        DateTime? minSaleDate = null,
        DateTime? maxSaleDate = null,
        string orderBy = "saleDate",
        bool orderDescending = true,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Sales
            .Include(s => s.Items)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(saleNumber))
            query = query.Where(s => s.SaleNumber.Contains(saleNumber));

        if (customerExternalId.HasValue)
            query = query.Where(s => s.CustomerExternalId == customerExternalId.Value);

        if (branchExternalId.HasValue)
            query = query.Where(s => s.BranchExternalId == branchExternalId.Value);

        if (cancelled.HasValue)
            query = query.Where(s => s.Cancelled == cancelled.Value);

        if (minSaleDate.HasValue)
            query = query.Where(s => s.SaleDate >= minSaleDate.Value);

        if (maxSaleDate.HasValue)
            query = query.Where(s => s.SaleDate <= maxSaleDate.Value);

        var totalCount = await query.CountAsync(cancellationToken);

        query = orderBy.ToLowerInvariant() switch
        {
            "totalamount" => orderDescending
                ? query.OrderByDescending(s => s.TotalAmount)
                : query.OrderBy(s => s.TotalAmount),
            _ => orderDescending
                ? query.OrderByDescending(s => s.SaleDate)
                : query.OrderBy(s => s.SaleDate)
        };

        var items = await query
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    private void DispatchAndClearEvents(Sale sale)
    {
        foreach (var domainEvent in sale.DomainEvents)
        {
            _logger.LogInformation(
                "Domain event {EventType} raised for sale {SaleId} ({SaleNumber})",
                domainEvent.GetType().Name,
                sale.Id,
                sale.SaleNumber);
        }

        sale.ClearDomainEvents();
    }
}
