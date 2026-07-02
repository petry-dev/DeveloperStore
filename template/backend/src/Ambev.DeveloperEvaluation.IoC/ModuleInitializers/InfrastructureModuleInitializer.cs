using Ambev.DeveloperEvaluation.Application.Sales.Events;
using Ambev.DeveloperEvaluation.Domain.Events;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using Ambev.DeveloperEvaluation.ORM;
using Ambev.DeveloperEvaluation.ORM.Repositories;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using Rebus.Config;
using Rebus.Routing.TypeBased;
using Rebus.ServiceProvider;
using Rebus.Transport.InMem;

namespace Ambev.DeveloperEvaluation.IoC.ModuleInitializers;

public class InfrastructureModuleInitializer : IModuleInitializer
{
    public void Initialize(WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<DbContext>(provider => provider.GetRequiredService<DefaultContext>());
        builder.Services.AddScoped<IUserRepository, UserRepository>();
        builder.Services.AddScoped<ISaleRepository, SaleRepository>();

        // MongoDB — domain event audit store
        var mongoConnectionString = builder.Configuration["MongoDb:ConnectionString"]
            ?? "mongodb://developer:ev%40luAt10n@localhost:27017";
        var mongoDatabaseName = builder.Configuration["MongoDb:DatabaseName"]
            ?? "developer_evaluation";

        builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoConnectionString));
        builder.Services.AddScoped<ISaleEventAuditStore>(sp =>
            new MongoDbSaleEventAuditStore(
                sp.GetRequiredService<IMongoClient>(),
                mongoDatabaseName,
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<MongoDbSaleEventAuditStore>>()));

        // Rebus — in-memory bus for domain event publishing
        var inMemNetwork = new InMemNetwork();
        builder.Services.AddSingleton(inMemNetwork);

        builder.Services.AddRebus(configure => configure
            .Transport(t => t.UseInMemoryTransport(inMemNetwork, "developer-evaluation"))
            .Routing(r => r.TypeBased()
                .Map<SaleCreatedEvent>("developer-evaluation")
                .Map<SaleModifiedEvent>("developer-evaluation")
                .Map<SaleCancelledEvent>("developer-evaluation")
                .Map<ItemCancelledEvent>("developer-evaluation")));

        builder.Services.AddRebusHandler<SaleCreatedEventHandler>();
        builder.Services.AddRebusHandler<SaleModifiedEventHandler>();
        builder.Services.AddRebusHandler<SaleCancelledEventHandler>();
        builder.Services.AddRebusHandler<ItemCancelledEventHandler>();
    }
}
