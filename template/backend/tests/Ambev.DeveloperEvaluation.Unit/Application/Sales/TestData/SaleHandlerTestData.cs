using Ambev.DeveloperEvaluation.Application.Sales.CreateSale;
using Bogus;

namespace Ambev.DeveloperEvaluation.Unit.Application.Sales.TestData;

public static class SaleHandlerTestData
{
    private static readonly Faker Faker = new();

    public static CreateSaleCommand GenerateValidCreateCommand()
    {
        return new CreateSaleCommand
        {
            SaleNumber = Faker.Random.AlphaNumeric(8).ToUpper(),
            SaleDate = Faker.Date.Recent(),
            CustomerExternalId = Guid.NewGuid(),
            CustomerName = Faker.Company.CompanyName(),
            BranchExternalId = Guid.NewGuid(),
            BranchName = Faker.Address.City(),
            Items =
            [
                new CreateSaleItemCommand
                {
                    ProductExternalId = Guid.NewGuid(),
                    ProductName = Faker.Commerce.ProductName(),
                    Quantity = Faker.Random.Int(1, 3),
                    UnitPrice = Math.Round((decimal)Faker.Random.Double(1, 100), 2)
                }
            ]
        };
    }
}
