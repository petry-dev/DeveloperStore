using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Ambev.DeveloperEvaluation.ORM.Repositories;

/// <summary>
/// Writes sale domain event audit records into a MongoDB collection.
/// Failures are logged and swallowed so they never break the main request flow.
/// </summary>
public class MongoDbSaleEventAuditStore : ISaleEventAuditStore
{
    private readonly IMongoCollection<BsonDocument> _collection;
    private readonly ILogger<MongoDbSaleEventAuditStore> _logger;

    public MongoDbSaleEventAuditStore(
        IMongoClient mongoClient,
        string databaseName,
        ILogger<MongoDbSaleEventAuditStore> logger)
    {
        var db = mongoClient.GetDatabase(databaseName);
        _collection = db.GetCollection<BsonDocument>("sale_event_audits");
        _logger = logger;
    }

    public async Task WriteAsync(SaleEventAudit audit, CancellationToken cancellationToken = default)
    {
        try
        {
            var doc = new BsonDocument
            {
                { "eventType", audit.EventType },
                { "saleId", audit.SaleId.ToString() },
                { "saleNumber", audit.SaleNumber },
                { "occurredAt", audit.OccurredAt }
            };

            await _collection.InsertOneAsync(doc, cancellationToken: cancellationToken);

            _logger.LogInformation(
                "Audit event {EventType} written to MongoDB for sale {SaleId} ({SaleNumber})",
                audit.EventType, audit.SaleId, audit.SaleNumber);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to write audit event {EventType} to MongoDB for sale {SaleId}",
                audit.EventType, audit.SaleId);
        }
    }
}
