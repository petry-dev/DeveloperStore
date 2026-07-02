using Ambev.DeveloperEvaluation.Application.Sales.CreateSale;
using Ambev.DeveloperEvaluation.Application.Sales.GetSaleById;
using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using AutoMapper;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Ambev.DeveloperEvaluation.Unit.Application.Sales;

public class GetSaleByIdHandlerTests
{
    private readonly ISaleRepository _saleRepository;
    private readonly IMapper _mapper;
    private readonly GetSaleByIdHandler _handler;

    public GetSaleByIdHandlerTests()
    {
        _saleRepository = Substitute.For<ISaleRepository>();
        _mapper = Substitute.For<IMapper>();
        _handler = new GetSaleByIdHandler(_saleRepository, _mapper);
    }

    private static Sale CreateTestSale()
    {
        return Sale.Create(
            "S001", DateTime.UtcNow,
            Guid.NewGuid(), "Customer",
            Guid.NewGuid(), "Branch",
            new[] { (Guid.NewGuid(), "Product", 2, 10m) });
    }

    [Fact(DisplayName = "Given existing sale id When query handled Then returns sale result")]
    public async Task Given_ExistingSaleId_When_QueryHandled_Then_ReturnsSaleResult()
    {
        // Given
        var sale = CreateTestSale();
        var query = new GetSaleByIdQuery(sale.Id);
        var expectedResult = new GetSaleByIdResult
        {
            Id = sale.Id,
            SaleNumber = sale.SaleNumber,
            Items = []
        };

        _saleRepository.GetByIdAsync(sale.Id, Arg.Any<CancellationToken>()).Returns(sale);
        _mapper.Map<GetSaleByIdResult>(sale).Returns(expectedResult);

        // When
        var result = await _handler.Handle(query, CancellationToken.None);

        // Then
        result.Should().NotBeNull();
        result.Id.Should().Be(sale.Id);
        result.SaleNumber.Should().Be(sale.SaleNumber);
    }

    [Fact(DisplayName = "Given nonexistent sale id When query handled Then throws KeyNotFoundException")]
    public async Task Given_NonexistentSaleId_When_QueryHandled_Then_ThrowsKeyNotFoundException()
    {
        // Given
        var query = new GetSaleByIdQuery(Guid.NewGuid());
        _saleRepository.GetByIdAsync(query.Id, Arg.Any<CancellationToken>()).Returns((Sale?)null);

        // When
        var act = () => _handler.Handle(query, CancellationToken.None);

        // Then
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }
}
