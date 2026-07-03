using Bogus;

namespace Ambev.DeveloperEvaluation.Functional.Sales.TestData;

/// <summary>
/// Bogus-based factory for functional test request payloads.
/// </summary>
public static class SaleFunctionalTestData
{
    private static readonly Faker Faker = new();

    public static object BuildCreateRequest(
        string? saleNumber = null,
        int quantity = 2,
        decimal unitPrice = 10m,
        Guid? customerId = null,
        Guid? branchId = null)
    {
        return new
        {
            saleNumber = saleNumber ?? Faker.Random.AlphaNumeric(10).ToUpper(),
            saleDate = Faker.Date.RecentOffset(7).UtcDateTime,
            customerExternalId = customerId ?? Guid.NewGuid(),
            customerName = Faker.Company.CompanyName(),
            branchExternalId = branchId ?? Guid.NewGuid(),
            branchName = Faker.Address.City(),
            items = new[]
            {
                new
                {
                    productExternalId = Guid.NewGuid(),
                    productName = Faker.Commerce.ProductName(),
                    quantity,
                    unitPrice
                }
            }
        };
    }

    public static object BuildUpdateRequest(
        int quantity = 3,
        decimal unitPrice = 20m)
    {
        return new
        {
            saleDate = Faker.Date.RecentOffset(7).UtcDateTime,
            customerExternalId = Guid.NewGuid(),
            customerName = Faker.Company.CompanyName(),
            branchExternalId = Guid.NewGuid(),
            branchName = Faker.Address.City(),
            items = new[]
            {
                new
                {
                    productExternalId = Guid.NewGuid(),
                    productName = Faker.Commerce.ProductName(),
                    quantity,
                    unitPrice
                }
            }
        };
    }

    public static object BuildTwoItemCreateRequest()
    {
        return new
        {
            saleNumber = Faker.Random.AlphaNumeric(10).ToUpper(),
            saleDate = Faker.Date.RecentOffset(7).UtcDateTime,
            customerExternalId = Guid.NewGuid(),
            customerName = Faker.Company.CompanyName(),
            branchExternalId = Guid.NewGuid(),
            branchName = Faker.Address.City(),
            items = new[]
            {
                new { productExternalId = Guid.NewGuid(), productName = "Item A", quantity = 1, unitPrice = 50m },
                new { productExternalId = Guid.NewGuid(), productName = "Item B", quantity = 1, unitPrice = 30m }
            }
        };
    }
}
