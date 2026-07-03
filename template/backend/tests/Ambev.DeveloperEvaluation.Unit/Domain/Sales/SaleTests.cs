using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Events;
using Ambev.DeveloperEvaluation.Unit.Domain.Sales.TestData;
using FluentAssertions;
using Xunit;

namespace Ambev.DeveloperEvaluation.Unit.Domain.Sales;

public class SaleTests
{
    [Fact(DisplayName = "Given valid data When sale created Then raises SaleCreatedEvent")]
    public void Given_ValidData_When_SaleCreated_Then_RaisesSaleCreatedEvent()
    {
        var sale = SaleTestData.GenerateValidSale();

        sale.DomainEvents.Should().ContainSingle(e => e is SaleCreatedEvent);
    }

    [Fact(DisplayName = "Given sale with item When TotalAmount computed Then equals sum of active items")]
    public void Given_SaleWithItem_When_TotalComputed_Then_EqualsActiveItemSum()
    {
        var sale = Sale.Create(
            "S001", DateTime.UtcNow,
            Guid.NewGuid(), "Customer",
            Guid.NewGuid(), "Branch",
            new[] { (Guid.NewGuid(), "Product", 5, 10m) });

        // 5 * 10 * 0.90 = 45
        sale.TotalAmount.Should().Be(45m);
    }

    [Fact(DisplayName = "Given active sale When cancelled Then Cancelled is true and raises event")]
    public void Given_ActiveSale_When_Cancelled_Then_CancelledTrueAndEventRaised()
    {
        var sale = SaleTestData.GenerateValidSale();
        sale.ClearDomainEvents();

        sale.Cancel();

        sale.Cancelled.Should().BeTrue();
        sale.DomainEvents.Should().ContainSingle(e => e is SaleCancelledEvent);
    }

    [Fact(DisplayName = "Given already cancelled sale When cancelled again Then throws DomainException")]
    public void Given_CancelledSale_When_CancelledAgain_Then_ThrowsDomainException()
    {
        var sale = SaleTestData.GenerateValidSale();
        sale.Cancel();

        var act = () => sale.Cancel();

        act.Should().Throw<DomainException>()
           .WithMessage("*already cancelled*");
    }

    [Fact(DisplayName = "Given sale with item When item cancelled Then raises ItemCancelledEvent and recomputes total")]
    public void Given_SaleWithItem_When_ItemCancelled_Then_EventRaisedAndTotalRecomputed()
    {
        var sale = Sale.Create(
            "S001", DateTime.UtcNow,
            Guid.NewGuid(), "Customer",
            Guid.NewGuid(), "Branch",
            new[] { (Guid.NewGuid(), "Product", 4, 10m) });
        var itemId = sale.Items.First().Id;
        sale.ClearDomainEvents();

        sale.CancelItem(itemId);

        sale.DomainEvents.Should().ContainSingle(e => e is ItemCancelledEvent);
        sale.TotalAmount.Should().Be(0m);
    }

    [Fact(DisplayName = "Given valid data When sale updated Then raises SaleModifiedEvent")]
    public void Given_ValidData_When_SaleUpdated_Then_RaisesSaleModifiedEvent()
    {
        var sale = SaleTestData.GenerateValidSale();
        sale.ClearDomainEvents();

        sale.Update(
            DateTime.UtcNow,
            Guid.NewGuid(), "New Customer",
            Guid.NewGuid(), "New Branch",
            new[] { (Guid.NewGuid(), "New Product", 2, 5m) });

        sale.DomainEvents.Should().ContainSingle(e => e is SaleModifiedEvent);
    }
}
