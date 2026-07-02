using Ambev.DeveloperEvaluation.ORM;
using Ambev.DeveloperEvaluation.WebApi;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MongoDb;
using Testcontainers.PostgreSql;
using Xunit;

namespace Ambev.DeveloperEvaluation.Functional.Sales;

public class SalesWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _pgContainer = new PostgreSqlBuilder()
        .WithImage("postgres:13")
        .Build();

    private readonly MongoDbContainer _mongoContainer = new MongoDbBuilder("mongo:8.0")
        .Build();

    async Task IAsyncLifetime.InitializeAsync()
    {
        // Both containers must be running before the host is built so that
        // ConfigureWebHost can safely call GetConnectionString().
        await Task.WhenAll(_pgContainer.StartAsync(), _mongoContainer.StartAsync());

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DefaultContext>();
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await Task.WhenAll(_pgContainer.DisposeAsync().AsTask(), _mongoContainer.DisposeAsync().AsTask());
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(config =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "MongoDb:ConnectionString", _mongoContainer.GetConnectionString() },
                { "MongoDb:DatabaseName", "test_developer_evaluation" }
            });
        });

        builder.ConfigureServices(services =>
        {
            // Replace the DefaultContext options to use the PostgreSQL Testcontainer
            var descriptor = services.SingleOrDefault(d =>
                d.ServiceType == typeof(DbContextOptions<DefaultContext>));
            if (descriptor != null)
                services.Remove(descriptor);

            services.AddDbContext<DefaultContext>(options =>
                options.UseNpgsql(
                    _pgContainer.GetConnectionString(),
                    b => b.MigrationsAssembly("Ambev.DeveloperEvaluation.ORM")));
        });
    }
}
