using Ambev.DeveloperEvaluation.Application.Sales.CreateSale;
using Ambev.DeveloperEvaluation.Application.Sales.UpdateSale;
using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using AutoMapper;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Ambev.DeveloperEvaluation.Unit.Application.Sales;

public class UpdateSaleHandlerTests
{
    private readonly ISaleRepository _saleRepository;
    private readonly IMapper _mapper;
    private readonly UpdateSaleHandler _handler;

    public UpdateSaleHandlerTests()
    {
        _saleRepository = Substitute.For<ISaleRepository>();
        _mapper = Substitute.For<IMapper>();
        _handler = new UpdateSaleHandler(_saleRepository, _mapper);
    }

    private static Sale CreateTestSale()
    {
        return Sale.Create(
            "S001", DateTime.UtcNow,
            Guid.NewGuid(), "Customer",
            Guid.NewGuid(), "Branch",
            new[] { (Guid.NewGuid(), "Product", 2, 10m) });
    }

    [Fact(DisplayName = "Given valid command When handled Then updates sale and returns result")]
    public async Task Given_ValidCommand_When_Handled_Then_UpdatesSaleAndReturnsResult()
    {
        // Given
        var sale = CreateTestSale();
        var command = new UpdateSaleCommand
        {
            Id = sale.Id,
            SaleDate = DateTime.UtcNow,
            CustomerExternalId = Guid.NewGuid(),
            CustomerName = "Updated Customer",
            BranchExternalId = Guid.NewGuid(),
            BranchName = "Updated Branch",
            Items =
            [
                new UpdateSaleItemCommand
                {
                    ProductExternalId = Guid.NewGuid(),
                    ProductName = "New Product",
                    Quantity = 3,
                    UnitPrice = 20m
                }
            ]
        };
        var expectedResult = new UpdateSaleResult { Id = sale.Id };

        _saleRepository.GetByIdAsync(command.Id, Arg.Any<CancellationToken>()).Returns(sale);
        _saleRepository.UpdateAsync(Arg.Any<Sale>(), Arg.Any<CancellationToken>()).Returns(sale);
        _mapper.Map<UpdateSaleResult>(Arg.Any<Sale>()).Returns(expectedResult);

        // When
        var result = await _handler.Handle(command, CancellationToken.None);

        // Then
        result.Should().NotBeNull();
        await _saleRepository.Received(1).UpdateAsync(Arg.Any<Sale>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Given nonexistent sale id When handled Then throws KeyNotFoundException")]
    public async Task Given_NonexistentSaleId_When_Handled_Then_ThrowsKeyNotFoundException()
    {
        // Given
        var command = new UpdateSaleCommand
        {
            Id = Guid.NewGuid(),
            SaleDate = DateTime.UtcNow,
            CustomerExternalId = Guid.NewGuid(),
            CustomerName = "Customer",
            BranchExternalId = Guid.NewGuid(),
            BranchName = "Branch",
            Items =
            [
                new UpdateSaleItemCommand
                {
                    ProductExternalId = Guid.NewGuid(),
                    ProductName = "Product",
                    Quantity = 1,
                    UnitPrice = 10m
                }
            ]
        };

        _saleRepository.GetByIdAsync(command.Id, Arg.Any<CancellationToken>()).Returns((Sale?)null);

        // When
        var act = () => _handler.Handle(command, CancellationToken.None);

        // Then
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact(DisplayName = "Given invalid command When handled Then throws ValidationException")]
    public async Task Given_InvalidCommand_When_Handled_Then_ThrowsValidationException()
    {
        // Given
        var command = new UpdateSaleCommand(); // Missing required fields

        // When
        var act = () => _handler.Handle(command, CancellationToken.None);

        // Then
        await act.Should().ThrowAsync<FluentValidation.ValidationException>();
    }
}
