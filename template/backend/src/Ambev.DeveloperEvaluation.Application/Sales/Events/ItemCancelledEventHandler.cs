using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Events;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using Microsoft.Extensions.Logging;
using Rebus.Handlers;

namespace Ambev.DeveloperEvaluation.Application.Sales.Events;

public class ItemCancelledEventHandler : IHandleMessages<ItemCancelledEvent>
{
    private readonly ISaleEventAuditStore _auditStore;
    private readonly ILogger<ItemCancelledEventHandler> _logger;

    public ItemCancelledEventHandler(ISaleEventAuditStore auditStore, ILogger<ItemCancelledEventHandler> logger)
    {
        _auditStore = auditStore;
        _logger = logger;
    }

    public async Task Handle(ItemCancelledEvent message)
    {
        _logger.LogInformation(
            "ItemCancelled event received: SaleId={SaleId} SaleNumber={SaleNumber} ItemId={ItemId}",
            message.SaleId, message.SaleNumber, message.ItemId);

        await _auditStore.WriteAsync(new SaleEventAudit
        {
            EventType = nameof(ItemCancelledEvent),
            SaleId = message.SaleId,
            SaleNumber = message.SaleNumber,
            OccurredAt = DateTime.UtcNow
        });
    }
}
