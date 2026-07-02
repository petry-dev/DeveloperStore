using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.ORM;
using Ambev.DeveloperEvaluation.ORM.Repositories;
using Bogus;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.PostgreSql;
using Xunit;

namespace Ambev.DeveloperEvaluation.Integration.Sales;

public class SalesRepositoryIntegrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:13")
        .Build();

    private DefaultContext _context = null!;
    private SaleRepository _repository = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var options = new DbContextOptionsBuilder<DefaultContext>()
            .UseNpgsql(_container.GetConnectionString(),
                b => b.MigrationsAssembly("Ambev.DeveloperEvaluation.ORM"))
            .Options;

        _context = new DefaultContext(options);
        await _context.Database.MigrateAsync();

        _repository = new SaleRepository(_context, NullLogger<SaleRepository>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _container.DisposeAsync();
    }

    private static Sale BuildSale(string? saleNumber = null, Guid? customerExternalId = null,
        DateTime? saleDate = null, int quantity = 2, decimal unitPrice = 10m)
    {
        var faker = new Faker();
        return Sale.Create(
            saleNumber ?? faker.Random.AlphaNumeric(8).ToUpper(),
            saleDate ?? faker.Date.RecentOffset(30).UtcDateTime,
            customerExternalId ?? Guid.NewGuid(),
            faker.Company.CompanyName(),
            Guid.NewGuid(),
            faker.Address.City(),
            new[] { (Guid.NewGuid(), faker.Commerce.ProductName(), quantity, unitPrice) });
    }

    [Fact(DisplayName = "Given valid sale When created and retrieved Then all fields persisted correctly")]
    public async Task Given_ValidSale_When_CreatedAndRetrieved_Then_AllFieldsPersisted()
    {
        // Given
        var customerId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        var sale = Sale.Create(
            "INT-001",
            new DateTime(2025, 6, 15, 10, 0, 0, DateTimeKind.Utc),
            customerId, "Acme Corp",
            branchId, "Filial SP",
            new[] { (productId, "Widget X", 4, 50.00m) });

        // When
        var created = await _repository.CreateAsync(sale);
        var retrieved = await _repository.GetByIdAsync(created.Id);

        // Then
        retrieved.Should().NotBeNull();
        retrieved!.SaleNumber.Should().Be("INT-001");
        retrieved.CustomerExternalId.Should().Be(customerId);
        retrieved.CustomerName.Should().Be("Acme Corp");
        retrieved.BranchExternalId.Should().Be(branchId);
        retrieved.BranchName.Should().Be("Filial SP");
        retrieved.Cancelled.Should().BeFalse();
        retrieved.Items.Should().HaveCount(1);

        var item = retrieved.Items.First();
        item.ProductExternalId.Should().Be(productId);
        item.ProductName.Should().Be("Widget X");
        item.Quantity.Should().Be(4);
        item.UnitPrice.Should().Be(50.00m);
        item.Discount.Should().Be(0.10m);
        item.TotalAmount.Should().Be(180.00m); // 4 * 50 * 0.90
    }

    [Fact(DisplayName = "Given multiple sales When listed with pagination Then correct page returned")]
    public async Task Given_MultipleSales_When_ListedWithPagination_Then_CorrectPageReturned()
    {
        // Given — 5 sales with known dates
        var baseDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 5; i++)
        {
            var s = Sale.Create(
                $"PAG-{i:D3}", baseDate.AddDays(i),
                Guid.NewGuid(), "Customer",
                Guid.NewGuid(), "Branch",
                new[] { (Guid.NewGuid(), "Product", 1, 10m) });
            await _repository.CreateAsync(s);
        }

        // When — page 1, size 2, sorted SaleDate asc
        var (page1, total) = await _repository.ListAsync(1, 2, orderTerms: [("saleDate", false)]);

        // Then
        total.Should().BeGreaterThanOrEqualTo(5);
        page1.Should().HaveCount(2);
        page1.First().SaleDate.Should().BeBefore(page1.Last().SaleDate);

        // Page 2
        var (page2, _) = await _repository.ListAsync(2, 2, orderTerms: [("saleDate", false)]);
        page2.Should().HaveCount(2);
        page2.First().SaleDate.Should().BeAfter(page1.Last().SaleDate);
    }

    [Fact(DisplayName = "Given sales with different customers When filtered by customerExternalId Then only matching returned")]
    public async Task Given_SalesWithDifferentCustomers_When_FilteredByCustomerId_Then_OnlyMatchingReturned()
    {
        // Given
        var targetCustomerId = Guid.NewGuid();
        await _repository.CreateAsync(BuildSale(customerExternalId: targetCustomerId));
        await _repository.CreateAsync(BuildSale(customerExternalId: targetCustomerId));
        await _repository.CreateAsync(BuildSale(customerExternalId: Guid.NewGuid()));

        // When
        var (sales, total) = await _repository.ListAsync(1, 100, customerExternalId: targetCustomerId);

        // Then
        total.Should().Be(2);
        sales.Should().AllSatisfy(s => s.CustomerExternalId.Should().Be(targetCustomerId));
    }

    [Fact(DisplayName = "Given sales on different dates When filtered by date range Then only matching returned")]
    public async Task Given_SalesOnDifferentDates_When_FilteredByDateRange_Then_OnlyMatchingReturned()
    {
        // Given
        var jan = new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Utc);
        var mar = new DateTime(2024, 3, 15, 0, 0, 0, DateTimeKind.Utc);
        var jun = new DateTime(2024, 6, 15, 0, 0, 0, DateTimeKind.Utc);

        await _repository.CreateAsync(BuildSale(saleDate: jan));
        await _repository.CreateAsync(BuildSale(saleDate: mar));
        await _repository.CreateAsync(BuildSale(saleDate: jun));

        // When — February through April
        var (sales, total) = await _repository.ListAsync(
            1, 100,
            minSaleDate: new DateTime(2024, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            maxSaleDate: new DateTime(2024, 4, 30, 0, 0, 0, DateTimeKind.Utc));

        // Then
        total.Should().Be(1);
        sales.Single().SaleDate.Should().Be(mar);
    }

    [Fact(DisplayName = "Given active sale When cancelled and retrieved Then Cancelled flag is true")]
    public async Task Given_ActiveSale_When_CancelledAndRetrieved_Then_CancelledIsTrue()
    {
        // Given
        var sale = await _repository.CreateAsync(BuildSale());
        sale.ClearDomainEvents();

        // When
        sale.Cancel();
        sale.DomainEvents.Should().ContainSingle(e => e.GetType().Name == "SaleCancelledEvent");
        await _repository.UpdateAsync(sale);

        var retrieved = await _repository.GetByIdAsync(sale.Id);

        // Then
        retrieved!.Cancelled.Should().BeTrue();
    }

    [Fact(DisplayName = "Given duplicate SaleNumber When second sale inserted Then throws DbUpdateException")]
    public async Task Given_DuplicateSaleNumber_When_Inserted_Then_ThrowsDbUpdateException()
    {
        // Given
        const string saleNumber = "UNIQUE-001";
        await _repository.CreateAsync(BuildSale(saleNumber: saleNumber));

        // When / Then
        var duplicate = BuildSale(saleNumber: saleNumber);
        var act = async () => await _repository.CreateAsync(duplicate);

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact(DisplayName = "Given item with decimal price When saved and retrieved Then precision is preserved")]
    public async Task Given_ItemWithDecimalPrice_When_SavedAndRetrieved_Then_PrecisionPreserved()
    {
        // Given — exactly representable in decimal(18,2)
        var faker = new Faker();
        var sale = Sale.Create(
            faker.Random.AlphaNumeric(8).ToUpper(),
            DateTime.UtcNow,
            Guid.NewGuid(), faker.Company.CompanyName(),
            Guid.NewGuid(), faker.Address.City(),
            new[] { (Guid.NewGuid(), faker.Commerce.ProductName(), 1, 99.99m) });

        // When
        var created = await _repository.CreateAsync(sale);
        var retrieved = await _repository.GetByIdAsync(created.Id);

        // Then
        retrieved!.Items.First().UnitPrice.Should().Be(99.99m);
        retrieved.Items.First().TotalAmount.Should().Be(99.99m);
        retrieved.TotalAmount.Should().Be(99.99m);
    }

    [Fact(DisplayName = "Given saleNumber with wildcard suffix When filtered Then StartsWith matching returned")]
    public async Task Given_SaleNumberWildcard_When_StartsWithFilter_Then_OnlyMatchingReturned()
    {
        // Given
        var faker = new Faker();
        await _repository.CreateAsync(BuildSale(saleNumber: "WILD-001"));
        await _repository.CreateAsync(BuildSale(saleNumber: "WILD-002"));
        await _repository.CreateAsync(BuildSale(saleNumber: faker.Random.AlphaNumeric(8).ToUpper()));

        // When — saleNumber=WILD* → StartsWith "WILD"
        var (sales, total) = await _repository.ListAsync(1, 100, saleNumber: "WILD*");

        // Then
        total.Should().Be(2);
        sales.Should().AllSatisfy(s => s.SaleNumber.Should().StartWith("WILD"));
    }
}
