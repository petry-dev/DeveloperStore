using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Events;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using Microsoft.Extensions.Logging;
using Rebus.Handlers;

namespace Ambev.DeveloperEvaluation.Application.Sales.Events;

public class SaleModifiedEventHandler : IHandleMessages<SaleModifiedEvent>
{
    private readonly ISaleEventAuditStore _auditStore;
    private readonly ILogger<SaleModifiedEventHandler> _logger;

    public SaleModifiedEventHandler(ISaleEventAuditStore auditStore, ILogger<SaleModifiedEventHandler> logger)
    {
        _auditStore = auditStore;
        _logger = logger;
    }

    public async Task Handle(SaleModifiedEvent message)
    {
        _logger.LogInformation(
            "SaleModified event received: SaleId={SaleId} SaleNumber={SaleNumber}",
            message.SaleId, message.SaleNumber);

        await _auditStore.WriteAsync(new SaleEventAudit
        {
            EventType = nameof(SaleModifiedEvent),
            SaleId = message.SaleId,
            SaleNumber = message.SaleNumber,
            OccurredAt = DateTime.UtcNow
        });
    }
}
