using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Events;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using Microsoft.Extensions.Logging;
using Rebus.Handlers;

namespace Ambev.DeveloperEvaluation.Application.Sales.Events;

public class SaleCancelledEventHandler : IHandleMessages<SaleCancelledEvent>
{
    private readonly ISaleEventAuditStore _auditStore;
    private readonly ILogger<SaleCancelledEventHandler> _logger;

    public SaleCancelledEventHandler(ISaleEventAuditStore auditStore, ILogger<SaleCancelledEventHandler> logger)
    {
        _auditStore = auditStore;
        _logger = logger;
    }

    public async Task Handle(SaleCancelledEvent message)
    {
        _logger.LogInformation(
            "SaleCancelled event received: SaleId={SaleId} SaleNumber={SaleNumber}",
            message.SaleId, message.SaleNumber);

        await _auditStore.WriteAsync(new SaleEventAudit
        {
            EventType = nameof(SaleCancelledEvent),
            SaleId = message.SaleId,
            SaleNumber = message.SaleNumber,
            OccurredAt = DateTime.UtcNow
        });
    }
}
