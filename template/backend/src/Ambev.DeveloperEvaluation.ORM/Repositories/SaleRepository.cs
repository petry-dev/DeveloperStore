using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Rebus.Bus;

namespace Ambev.DeveloperEvaluation.ORM.Repositories;

/// <summary>
/// Implementation of ISaleRepository using Entity Framework Core.
/// Domain events raised by the Sale aggregate are published via Rebus after SaveChanges.
/// </summary>
public class SaleRepository : ISaleRepository
{
    private readonly DefaultContext _context;
    private readonly ILogger<SaleRepository> _logger;
    private readonly IBus? _bus;

    public SaleRepository(DefaultContext context, ILogger<SaleRepository> logger, IBus? bus = null)
    {
        _context = context;
        _logger = logger;
        _bus = bus;
    }

    public async Task<Sale> CreateAsync(Sale sale, CancellationToken cancellationToken = default)
    {
        await _context.Sales.AddAsync(sale, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await DispatchAndClearEventsAsync(sale, cancellationToken);
        return sale;
    }

    public async Task<Sale?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Sales
            .Include(s => s.Items)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public async Task<Sale> UpdateAsync(Sale sale, CancellationToken cancellationToken = default)
    {
        // Detach any tracked SaleItem entries so they don't conflict with the bulk delete
        // or the re-insert below. EF Core's cascade / concurrency checks on those tracked
        // objects are the source of DbUpdateConcurrencyException in the Update flow.
        foreach (var entry in _context.ChangeTracker.Entries<SaleItem>().ToList())
            entry.State = EntityState.Detached;

        // Wipe all items for this sale at the DB level, then re-insert the current set.
        // Works for all three call sites:
        //   CancelSale   → same items re-inserted (unchanged data)
        //   CancelItem   → same items re-inserted; the cancelled one carries Cancelled=true
        //   UpdateSale   → old items gone, new items inserted
        await _context.SaleItems
            .Where(i => i.SaleId == sale.Id)
            .ExecuteDeleteAsync(cancellationToken);

        _context.SaleItems.AddRange(sale.Items);

        _context.Entry(sale).State = EntityState.Modified;

        await _context.SaveChangesAsync(cancellationToken);
        await DispatchAndClearEventsAsync(sale, cancellationToken);
        return sale;
    }

    /// <summary>
    /// Returns a filtered, sorted, and paginated list of sales.
    /// saleNumber supports wildcards: "ABC*" = StartsWith, "*Corp" = EndsWith, "*AB*" = Contains.
    /// orderTerms: first pair uses OrderBy, subsequent pairs use ThenBy; defaults to saleDate desc.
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
        IReadOnlyList<(string Field, bool Descending)>? orderTerms = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Sales
            .Include(s => s.Items)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(saleNumber))
        {
            var startsWild = saleNumber.StartsWith('*');
            var endsWild = saleNumber.EndsWith('*');
            var value = saleNumber.Trim('*');

            if (startsWild && endsWild)
                query = query.Where(s => s.SaleNumber.Contains(value));
            else if (startsWild)
                query = query.Where(s => s.SaleNumber.EndsWith(value));
            else if (endsWild)
                query = query.Where(s => s.SaleNumber.StartsWith(value));
            else
                query = query.Where(s => s.SaleNumber == value);
        }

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

        query = ApplyOrdering(query, orderTerms);

        var items = await query
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    private static IQueryable<Sale> ApplyOrdering(
        IQueryable<Sale> query,
        IReadOnlyList<(string Field, bool Descending)>? terms)
    {
        var effective = terms is { Count: > 0 } ? terms : [("saleDate", true)];

        IOrderedQueryable<Sale>? ordered = null;
        foreach (var (field, desc) in effective)
        {
            ordered = ordered is null
                ? ApplyFirst(query, field, desc)
                : ApplyThen(ordered, field, desc);
        }

        return ordered ?? query.OrderByDescending(s => s.SaleDate);
    }

    private static IOrderedQueryable<Sale> ApplyFirst(IQueryable<Sale> q, string field, bool desc) =>
        field.ToLowerInvariant() switch
        {
            "salenumber" => desc ? q.OrderByDescending(s => s.SaleNumber) : q.OrderBy(s => s.SaleNumber),
            "totalamount" => desc ? q.OrderByDescending(s => s.TotalAmount) : q.OrderBy(s => s.TotalAmount),
            "cancelled" => desc ? q.OrderByDescending(s => s.Cancelled) : q.OrderBy(s => s.Cancelled),
            _ => desc ? q.OrderByDescending(s => s.SaleDate) : q.OrderBy(s => s.SaleDate)
        };

    private static IOrderedQueryable<Sale> ApplyThen(IOrderedQueryable<Sale> q, string field, bool desc) =>
        field.ToLowerInvariant() switch
        {
            "salenumber" => desc ? q.ThenByDescending(s => s.SaleNumber) : q.ThenBy(s => s.SaleNumber),
            "totalamount" => desc ? q.ThenByDescending(s => s.TotalAmount) : q.ThenBy(s => s.TotalAmount),
            "cancelled" => desc ? q.ThenByDescending(s => s.Cancelled) : q.ThenBy(s => s.Cancelled),
            _ => desc ? q.ThenByDescending(s => s.SaleDate) : q.ThenBy(s => s.SaleDate)
        };

    protected virtual async Task DispatchAndClearEventsAsync(Sale sale, CancellationToken cancellationToken = default)
    {
        foreach (var domainEvent in sale.DomainEvents)
        {
            if (_bus is not null)
            {
                await _bus.Send(domainEvent);
            }

            _logger.LogInformation(
                "Domain event {EventType} raised for sale {SaleId} ({SaleNumber})",
                domainEvent.GetType().Name,
                sale.Id,
                sale.SaleNumber);
        }

        sale.ClearDomainEvents();
    }
}
