using Ambev.DeveloperEvaluation.Application.Sales.GetSaleById;
using Ambev.DeveloperEvaluation.Application.Sales.ListSales;
using Ambev.DeveloperEvaluation.Domain.Entities;
using Ambev.DeveloperEvaluation.Domain.Repositories;
using AutoMapper;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Ambev.DeveloperEvaluation.Unit.Application.Sales;

public class ListSalesHandlerTests
{
    private readonly ISaleRepository _saleRepository;
    private readonly IMapper _mapper;
    private readonly ListSalesHandler _handler;

    public ListSalesHandlerTests()
    {
        _saleRepository = Substitute.For<ISaleRepository>();
        _mapper = Substitute.For<IMapper>();
        _handler = new ListSalesHandler(_saleRepository, _mapper);
    }

    private static Sale CreateTestSale()
    {
        return Sale.Create(
            "S001", DateTime.UtcNow,
            Guid.NewGuid(), "Customer",
            Guid.NewGuid(), "Branch",
            new[] { (Guid.NewGuid(), "Product", 2, 10m) });
    }

    [Fact(DisplayName = "Given valid query When handled Then returns paginated list")]
    public async Task Given_ValidQuery_When_Handled_Then_ReturnsPaginatedList()
    {
        // Given
        var sale = CreateTestSale();
        var sales = new List<Sale> { sale };
        var query = new ListSalesQuery { Page = 1, Size = 10 };
        var mappedResults = new List<GetSaleByIdResult> { new() { Id = sale.Id } };

        _saleRepository.ListAsync(
            Arg.Any<int>(), Arg.Any<int>(),
            Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(),
            Arg.Any<bool?>(), Arg.Any<DateTime?>(), Arg.Any<DateTime?>(),
            Arg.Any<IReadOnlyList<(string, bool)>?>(), Arg.Any<CancellationToken>())
            .Returns((sales.AsEnumerable(), 1));

        _mapper.Map<IEnumerable<GetSaleByIdResult>>(Arg.Any<IEnumerable<Sale>>()).Returns(mappedResults);

        // When
        var result = await _handler.Handle(query, CancellationToken.None);

        // Then
        result.Should().NotBeNull();
        result.TotalCount.Should().Be(1);
        result.CurrentPage.Should().Be(1);
        result.PageSize.Should().Be(10);
        result.Items.Should().HaveCount(1);
    }

    [Fact(DisplayName = "Given page size over 100 When handled Then clamps to 100")]
    public async Task Given_PageSizeOver100_When_Handled_Then_ClampsTo100()
    {
        // Given
        var query = new ListSalesQuery { Page = 1, Size = 200 };

        _saleRepository.ListAsync(
            1, 100,
            Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(),
            Arg.Any<bool?>(), Arg.Any<DateTime?>(), Arg.Any<DateTime?>(),
            Arg.Any<IReadOnlyList<(string, bool)>?>(), Arg.Any<CancellationToken>())
            .Returns((Enumerable.Empty<Sale>(), 0));

        _mapper.Map<IEnumerable<GetSaleByIdResult>>(Arg.Any<IEnumerable<Sale>>())
            .Returns(Enumerable.Empty<GetSaleByIdResult>());

        // When
        var result = await _handler.Handle(query, CancellationToken.None);

        // Then
        result.PageSize.Should().Be(100);
    }

    [Fact(DisplayName = "Given _order string When handled Then parsed into order terms")]
    public async Task Given_OrderString_When_Handled_Then_ParsedCorrectly()
    {
        // Given — multi-field ordering
        var query = new ListSalesQuery { Page = 1, Size = 10, Order = "totalAmount desc, saleDate asc" };

        IReadOnlyList<(string, bool)>? capturedTerms = null;
        _saleRepository.ListAsync(
            Arg.Any<int>(), Arg.Any<int>(),
            Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(),
            Arg.Any<bool?>(), Arg.Any<DateTime?>(), Arg.Any<DateTime?>(),
            Arg.Do<IReadOnlyList<(string, bool)>?>(t => capturedTerms = t),
            Arg.Any<CancellationToken>())
            .Returns((Enumerable.Empty<Sale>(), 0));

        _mapper.Map<IEnumerable<GetSaleByIdResult>>(Arg.Any<IEnumerable<Sale>>())
            .Returns(Enumerable.Empty<GetSaleByIdResult>());

        // When
        await _handler.Handle(query, CancellationToken.None);

        // Then
        capturedTerms.Should().NotBeNull();
        capturedTerms!.Should().HaveCount(2);
        capturedTerms[0].Should().Be(("totalAmount", true));
        capturedTerms[1].Should().Be(("saleDate", false));
    }
}
