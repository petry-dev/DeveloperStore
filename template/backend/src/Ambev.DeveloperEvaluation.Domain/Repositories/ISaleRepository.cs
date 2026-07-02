using Ambev.DeveloperEvaluation.Domain.Entities;

namespace Ambev.DeveloperEvaluation.Domain.Repositories;

/// <summary>
/// Repository interface for Sale aggregate operations
/// </summary>
public interface ISaleRepository
{
    /// <summary>Creates a new sale</summary>
    Task<Sale> CreateAsync(Sale sale, CancellationToken cancellationToken = default);

    /// <summary>Retrieves a sale by its unique identifier, including items</summary>
    Task<Sale?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Persists changes to an existing sale</summary>
    Task<Sale> UpdateAsync(Sale sale, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a paginated, filtered, and sorted list of sales with the total count.
    /// Wildcards on saleNumber: prefix * = EndsWith, suffix * = StartsWith, both = Contains.
    /// orderTerms: ordered list of (field, descending) pairs; defaults to saleDate desc.
    /// </summary>
    Task<(IEnumerable<Sale> Sales, int TotalCount)> ListAsync(
        int page,
        int size,
        string? saleNumber = null,
        Guid? customerExternalId = null,
        Guid? branchExternalId = null,
        bool? cancelled = null,
        DateTime? minSaleDate = null,
        DateTime? maxSaleDate = null,
        IReadOnlyList<(string Field, bool Descending)>? orderTerms = null,
        CancellationToken cancellationToken = default);
}
