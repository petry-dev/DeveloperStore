using Ambev.DeveloperEvaluation.Domain.Entities;
using Bogus;

namespace Ambev.DeveloperEvaluation.Unit.Domain.Sales.TestData;

public static class SaleTestData
{
    private static readonly Faker Faker = new();

    public static Sale GenerateValidSale(int itemCount = 1)
    {
        var items = Enumerable.Range(0, itemCount)
            .Select(_ => (
                ProductExternalId: Guid.NewGuid(),
                ProductName: Faker.Commerce.ProductName(),
                Quantity: Faker.Random.Int(1, 3),
                UnitPrice: Math.Round((decimal)Faker.Random.Double(1, 100), 2)
            ));

        return Sale.Create(
            saleNumber: Faker.Random.AlphaNumeric(8).ToUpper(),
            saleDate: Faker.Date.Recent(),
            customerExternalId: Guid.NewGuid(),
            customerName: Faker.Company.CompanyName(),
            branchExternalId: Guid.NewGuid(),
            branchName: Faker.Address.City(),
            items: items);
    }
}
