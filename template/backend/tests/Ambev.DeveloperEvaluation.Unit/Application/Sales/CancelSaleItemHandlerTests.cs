using Ambev.DeveloperEvaluation.Application.Sales.CancelSaleItem;
using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Ambev.DeveloperEvaluation.Unit.Application.Sales;

public class CancelSaleItemHandlerTests
{
    private readonly ISaleRepository _saleRepository;
    private readonly CancelSaleItemHandler _handler;

    public CancelSaleItemHandlerTests()
    {
        _saleRepository = Substitute.For<ISaleRepository>();
        _handler = new CancelSaleItemHandler(_saleRepository);
    }

    private static Sale CreateTestSale()
    {
        return Sale.Create(
            "S001", DateTime.UtcNow,
            Guid.NewGuid(), "Customer",
            Guid.NewGuid(), "Branch",
            new[] { (Guid.NewGuid(), "Product", 5, 10m) });
    }

    [Fact(DisplayName = "Given valid sale and item id When cancel item command handled Then item is cancelled and total recomputed")]
    public async Task Given_ValidSaleAndItemId_When_CancelItemCommandHandled_Then_ItemCancelledAndTotalRecomputed()
    {
        // Given
        var sale = CreateTestSale();
        var itemId = sale.Items.First().Id;
        var command = new CancelSaleItemCommand { SaleId = sale.Id, ItemId = itemId };

        _saleRepository.GetByIdAsync(sale.Id, Arg.Any<CancellationToken>()).Returns(sale);
        _saleRepository.UpdateAsync(Arg.Any<Sale>(), Arg.Any<CancellationToken>()).Returns(sale);

        // When
        var result = await _handler.Handle(command, CancellationToken.None);

        // Then
        result.Success.Should().BeTrue();
        result.NewTotalAmount.Should().Be(0m);
        await _saleRepository.Received(1).UpdateAsync(Arg.Any<Sale>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Given nonexistent sale id When cancel item command handled Then throws KeyNotFoundException")]
    public async Task Given_NonexistentSaleId_When_CancelItemCommandHandled_Then_ThrowsKeyNotFoundException()
    {
        // Given
        var command = new CancelSaleItemCommand { SaleId = Guid.NewGuid(), ItemId = Guid.NewGuid() };
        _saleRepository.GetByIdAsync(command.SaleId, Arg.Any<CancellationToken>()).Returns((Sale?)null);

        // When
        var act = () => _handler.Handle(command, CancellationToken.None);

        // Then
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact(DisplayName = "Given nonexistent item id When cancel item command handled Then throws KeyNotFoundException")]
    public async Task Given_NonexistentItemId_When_CancelItemCommandHandled_Then_ThrowsKeyNotFoundException()
    {
        // Given
        var sale = CreateTestSale();
        var command = new CancelSaleItemCommand { SaleId = sale.Id, ItemId = Guid.NewGuid() };

        _saleRepository.GetByIdAsync(sale.Id, Arg.Any<CancellationToken>()).Returns(sale);

        // When
        var act = () => _handler.Handle(command, CancellationToken.None);

        // Then
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }
}
