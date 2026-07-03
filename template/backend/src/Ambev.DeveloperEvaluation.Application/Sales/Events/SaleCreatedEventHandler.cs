using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Events;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using Microsoft.Extensions.Logging;
using Rebus.Handlers;

namespace Ambev.DeveloperEvaluation.Application.Sales.Events;

public class SaleCreatedEventHandler : IHandleMessages<SaleCreatedEvent>
{
    private readonly ISaleEventAuditStore _auditStore;
    private readonly ILogger<SaleCreatedEventHandler> _logger;

    public SaleCreatedEventHandler(ISaleEventAuditStore auditStore, ILogger<SaleCreatedEventHandler> logger)
    {
        _auditStore = auditStore;
        _logger = logger;
    }

    public async Task Handle(SaleCreatedEvent message)
    {
        _logger.LogInformation(
            "SaleCreated event received: SaleId={SaleId} SaleNumber={SaleNumber}",
            message.SaleId, message.SaleNumber);

        await _auditStore.WriteAsync(new SaleEventAudit
        {
            EventType = nameof(SaleCreatedEvent),
            SaleId = message.SaleId,
            SaleNumber = message.SaleNumber,
            OccurredAt = DateTime.UtcNow
        });
    }
}
