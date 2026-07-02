using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Events;
using FluentAssertions;
using Xunit;

namespace Ambev.DeveloperEvaluation.Unit.Domain.Sales;

public class SaleItemTests
{
    private static Sale CreateSaleWithItem(int quantity, decimal unitPrice = 10m)
    {
        return Sale.Create(
            "S001", DateTime.UtcNow,
            Guid.NewGuid(), "Customer",
            Guid.NewGuid(), "Branch",
            new[] { (Guid.NewGuid(), "Product", quantity, unitPrice) });
    }

    [Theory(DisplayName = "Discount is 0% for quantities below 4")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Given_QuantityBelow4_When_ItemCreated_Then_DiscountIsZero(int quantity)
    {
        var sale = CreateSaleWithItem(quantity, 10m);
        var item = sale.Items.First();

        item.Discount.Should().Be(0m);
        item.TotalAmount.Should().Be(quantity * 10m);
    }

    [Theory(DisplayName = "Discount is 10% for quantities 4 to 9")]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(9)]
    public void Given_QuantityBetween4And9_When_ItemCreated_Then_DiscountIs10Percent(int quantity)
    {
        var sale = CreateSaleWithItem(quantity, 10m);
        var item = sale.Items.First();

        item.Discount.Should().Be(0.10m);
        item.TotalAmount.Should().Be(quantity * 10m * 0.90m);
    }

    [Theory(DisplayName = "Discount is 20% for quantities 10 to 20")]
    [InlineData(10)]
    [InlineData(15)]
    [InlineData(20)]
    public void Given_QuantityBetween10And20_When_ItemCreated_Then_DiscountIs20Percent(int quantity)
    {
        var sale = CreateSaleWithItem(quantity, 10m);
        var item = sale.Items.First();

        item.Discount.Should().Be(0.20m);
        item.TotalAmount.Should().Be(quantity * 10m * 0.80m);
    }

    [Fact(DisplayName = "Given quantity above 20 When item created Then throws DomainException")]
    public void Given_QuantityAbove20_When_ItemCreated_Then_ThrowsDomainException()
    {
        var act = () => CreateSaleWithItem(21);

        act.Should().Throw<DomainException>()
           .WithMessage("*20*");
    }

    [Fact(DisplayName = "Given active item When cancelled Then flag is set and contributes zero to sale total")]
    public void Given_ActiveItem_When_Cancelled_Then_FlagSetAndSaleTotalReduced()
    {
        var sale = CreateSaleWithItem(5, 10m);
        var itemId = sale.Items.First().Id;
        var totalBefore = sale.TotalAmount;

        sale.CancelItem(itemId);

        sale.Items.First().Cancelled.Should().BeTrue();
        sale.TotalAmount.Should().Be(0m);
        totalBefore.Should().BeGreaterThan(0m);
    }
}
