using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ambev.DeveloperEvaluation.Functional.Sales.TestData;
using FluentAssertions;
using Xunit;

namespace Ambev.DeveloperEvaluation.Functional.Sales;

public class SalesControllerFunctionalTests : IClassFixture<SalesWebApplicationFactory>
{
    private readonly HttpClient _client;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public SalesControllerFunctionalTests(SalesWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<Guid> CreateSaleAndGetIdAsync(int quantity = 2, decimal unitPrice = 10m)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/sales", SaleFunctionalTestData.BuildCreateRequest(quantity: quantity, unitPrice: unitPrice));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await ParseDataAsync<SaleDto>(response);
        return body.Id;
    }

    private static async Task<T> ParseDataAsync<T>(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        var doc = JsonDocument.Parse(json);
        var dataElement = doc.RootElement.GetProperty("data");
        return JsonSerializer.Deserialize<T>(dataElement.GetRawText(), JsonOptions)!;
    }

    [Fact(DisplayName = "POST /api/sales with valid payload returns 201 Created with Location header")]
    public async Task Post_ValidPayload_Returns201WithLocation()
    {
        // Given
        var request = SaleFunctionalTestData.BuildCreateRequest(saleNumber: "FUNC-001A");

        // When
        var response = await _client.PostAsJsonAsync("/api/sales", request);

        // Then
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();

        var sale = await ParseDataAsync<SaleDto>(response);
        sale.Id.Should().NotBeEmpty();
        sale.SaleNumber.Should().Be("FUNC-001A");
    }

    [Fact(DisplayName = "POST /api/sales with quantity 21 returns 400 with limit message")]
    public async Task Post_Quantity21_Returns400WithLimitMessage()
    {
        // Given
        var request = SaleFunctionalTestData.BuildCreateRequest(quantity: 21);

        // When
        var response = await _client.PostAsJsonAsync("/api/sales", request);

        // Then
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().Contain("20");
    }

    [Fact(DisplayName = "POST /api/sales with quantity 5 returns Discount 0.10 and correct TotalAmount")]
    public async Task Post_Quantity5_Returns10PercentDiscount()
    {
        // Given
        var request = SaleFunctionalTestData.BuildCreateRequest(quantity: 5, unitPrice: 100m);

        // When
        var response = await _client.PostAsJsonAsync("/api/sales", request);

        // Then
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var sale = await ParseDataAsync<SaleDto>(response);
        var item = sale.Items.First();
        item.Discount.Should().Be(0.10m);
        item.TotalAmount.Should().Be(450m); // 5 * 100 * 0.90
        sale.TotalAmount.Should().Be(450m);
    }

    [Fact(DisplayName = "POST /api/sales with quantity 10 returns Discount 0.20 and correct TotalAmount")]
    public async Task Post_Quantity10_Returns20PercentDiscount()
    {
        // Given
        var request = SaleFunctionalTestData.BuildCreateRequest(quantity: 10, unitPrice: 100m);

        // When
        var response = await _client.PostAsJsonAsync("/api/sales", request);

        // Then
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var sale = await ParseDataAsync<SaleDto>(response);
        var item = sale.Items.First();
        item.Discount.Should().Be(0.20m);
        item.TotalAmount.Should().Be(800m); // 10 * 100 * 0.80
    }

    [Fact(DisplayName = "GET /api/sales/{id} with existing id returns 200 with full body")]
    public async Task Get_ExistingId_Returns200WithBody()
    {
        // Given
        var id = await CreateSaleAndGetIdAsync();

        // When
        var response = await _client.GetAsync($"/api/sales/{id}");

        // Then
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var sale = await ParseDataAsync<SaleDto>(response);
        sale.Id.Should().Be(id);
        sale.Items.Should().HaveCount(1);
    }

    [Fact(DisplayName = "GET /api/sales/{id} with unknown id returns 404")]
    public async Task Get_UnknownId_Returns404()
    {
        // When
        var response = await _client.GetAsync($"/api/sales/{Guid.NewGuid()}");

        // Then
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().Contain("ResourceNotFound");
    }

    [Fact(DisplayName = "GET /api/sales returns paginated list filtered by customerExternalId")]
    public async Task Get_List_FiltersByCustomerId()
    {
        // Given
        var customerId = Guid.NewGuid();
        await _client.PostAsJsonAsync("/api/sales", SaleFunctionalTestData.BuildCreateRequest(customerId: customerId));
        await _client.PostAsJsonAsync("/api/sales", SaleFunctionalTestData.BuildCreateRequest(customerId: customerId));
        await _client.PostAsJsonAsync("/api/sales", SaleFunctionalTestData.BuildCreateRequest(customerId: Guid.NewGuid()));

        // When — uses convention query params
        var response = await _client.GetAsync(
            $"/api/sales?customerExternalId={customerId}&_page=1&_size=50");

        // Then
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        var doc = JsonDocument.Parse(json);

        // Verify envelope shape: { data: [...], totalItems: N, currentPage: N, totalPages: N }
        doc.RootElement.TryGetProperty("totalItems", out _).Should().BeTrue("response should have totalItems");
        doc.RootElement.TryGetProperty("currentPage", out _).Should().BeTrue("response should have currentPage");
        doc.RootElement.TryGetProperty("totalPages", out _).Should().BeTrue("response should have totalPages");

        var sales = JsonSerializer.Deserialize<SaleDto[]>(
            doc.RootElement.GetProperty("data").GetRawText(), JsonOptions)!;
        sales.Should().OnlyContain(s => s.CustomerExternalId == customerId);
    }

    [Fact(DisplayName = "PUT /api/sales/{id} updates sale and returns 200 with new data")]
    public async Task Put_ExistingSale_Returns200WithUpdatedData()
    {
        // Given
        var id = await CreateSaleAndGetIdAsync();
        var updateRequest = SaleFunctionalTestData.BuildUpdateRequest();

        // When
        var response = await _client.PutAsJsonAsync($"/api/sales/{id}", updateRequest);

        // Then
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var sale = await ParseDataAsync<SaleDto>(response);
        sale.Items.Should().HaveCount(1);
    }

    [Fact(DisplayName = "PATCH /api/sales/{id}/cancel first call returns 200; second call returns 400")]
    public async Task Patch_Cancel_FirstOk_SecondBadRequest()
    {
        // Given
        var id = await CreateSaleAndGetIdAsync();

        // When — first cancel
        var first = await _client.PatchAsync($"/api/sales/{id}/cancel", null);

        // Then
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        // When — second cancel (domain rule: already cancelled)
        var second = await _client.PatchAsync($"/api/sales/{id}/cancel", null);

        // Then — error envelope must be { type, error, detail }
        second.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var json = await second.Content.ReadAsStringAsync();
        json.Should().Contain("BusinessRuleViolation");
        json.Should().Contain("already cancelled");
    }

    [Fact(DisplayName = "PATCH /api/sales/{id}/items/{itemId}/cancel returns 200 and recomputes TotalAmount")]
    public async Task Patch_CancelItem_Returns200AndRecomputesTotal()
    {
        // Given — sale with two items (50 + 30 = 80 total)
        var createResponse = await _client.PostAsJsonAsync(
            "/api/sales", SaleFunctionalTestData.BuildTwoItemCreateRequest());
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await ParseDataAsync<SaleDto>(createResponse);
        var itemIdToCancel = created.Items.First().Id;

        // When
        var response = await _client.PatchAsync(
            $"/api/sales/{created.Id}/items/{itemIdToCancel}/cancel", null);

        // Then
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var getResponse = await _client.GetAsync($"/api/sales/{created.Id}");
        var updated = await ParseDataAsync<SaleDto>(getResponse);
        updated.TotalAmount.Should().Be(30m);
        updated.Items.First(i => i.Id == itemIdToCancel).Cancelled.Should().BeTrue();
    }

    // DTOs used only for deserialization in tests
    private sealed record SaleDto(
        Guid Id, string SaleNumber, DateTime SaleDate,
        Guid CustomerExternalId, string CustomerName,
        Guid BranchExternalId, string BranchName,
        decimal TotalAmount, bool Cancelled,
        SaleItemDto[] Items);

    private sealed record SaleItemDto(
        Guid Id, Guid ProductExternalId, string ProductName,
        int Quantity, decimal UnitPrice, decimal Discount,
        decimal TotalAmount, bool Cancelled);
}
