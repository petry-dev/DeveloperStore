using Ambev.DeveloperEvaluation.Domain.Entities;

namespace Ambev.DeveloperEvaluation.Domain.Repositories;

/// <summary>
/// Port for writing sale domain event audit records to a NoSQL store (MongoDB).
/// </summary>
public interface ISaleEventAuditStore
{
    Task WriteAsync(SaleEventAudit audit, CancellationToken cancellationToken = default);
}
