using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HealthPractiseSupportOffice.IntegrationTests;

public sealed class ProductsApiTests
{
    [Fact]
    public async Task Crud_endpoints_create_read_update_and_delete_products()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateInitializedClient("products.read products.write");

        var createdResponse = await client.PostAsJsonAsync("/api/v1/products", Request("SKU-CRUD", "Original", 12.50m));
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        Assert.NotNull(createdResponse.Headers.Location);
        var created = await createdResponse.Content.ReadFromJsonAsync<ProductDto>();
        Assert.NotNull(created);
        Assert.Equal("SKU-CRUD", created.Sku);

        var getResponse = await client.GetAsync(createdResponse.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var updateResponse = await client.PutAsJsonAsync($"/api/v1/products/{created.Id}", Request("SKU-CRUD", "Updated", 18.25m));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<ProductDto>();
        Assert.Equal("Updated", updated?.Name);
        Assert.Equal(18.25m, updated?.Price);

        var deleteResponse = await client.DeleteAsync($"/api/v1/products/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/products/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task List_supports_search_and_stable_pagination()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateInitializedClient("products.read products.write");
        await client.PostAsJsonAsync("/api/v1/products", Request("SKU-C", "Charlie", 3m));
        await client.PostAsJsonAsync("/api/v1/products", Request("SKU-A", "Alpha", 1m));
        await client.PostAsJsonAsync("/api/v1/products", Request("SKU-B", "Bravo", 2m));

        var page = await client.GetFromJsonAsync<ProductPageDto>("/api/v1/products?page=1&pageSize=2");
        Assert.NotNull(page);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(2, page.Items.Count);
        Assert.Equal(new[] { "Alpha", "Bravo" }, page.Items.Select(item => item.Name));

        var search = await client.GetFromJsonAsync<ProductPageDto>("/api/v1/products?search=SKU-C");
        Assert.NotNull(search);
        Assert.Single(search.Items);
        Assert.Equal("SKU-C", search.Items[0].Sku);
    }

    [Fact]
    public async Task Invalid_payload_returns_problem_details()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateInitializedClient("products.write");

        using var response = await client.PostAsync("/api/v1/products", JsonContent.Create(new
        {
            sku = "",
            name = "",
            price = 0
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.TryGetProperty("traceId", out _));
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.1", body.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Invalid_pagination_query_returns_bad_request()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateInitializedClient("products.read");

        using var response = await client.GetAsync("/api/v1/products?page=0&pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Missing_product_returns_not_found_problem_details()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateInitializedClient("products.read");

        using var response = await client.GetAsync($"/api/v1/products/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Unknown_route_returns_problem_details_with_trace_id()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateInitializedClient();

        using var response = await client.GetAsync("/api/v1/unknown");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Duplicate_sku_returns_conflict()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateInitializedClient("products.write");
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/products", Request("SKU-DUP", "One", 1m))).StatusCode);

        using var duplicate = await client.PostAsJsonAsync("/api/v1/products", Request("SKU-DUP", "Two", 2m));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Missing_credentials_return_unauthorized()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateInitializedClient(authenticated: false);

        using var response = await client.GetAsync("/api/v1/products");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Authenticated_caller_without_scope_returns_forbidden()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateInitializedClient();

        using var response = await client.GetAsync("/api/v1/products");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Rate_limit_rejects_excess_requests_with_problem_details()
    {
        using var factory = new TestApplicationFactory(rateLimit: 1);
        using var client = factory.CreateInitializedClient("products.read");
        Assert.Equal(1, factory.Services.GetRequiredService<IConfiguration>().GetValue<int>("RateLimit:PermitLimit"));
        var productsEndpoint = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Single(endpoint => endpoint.DisplayName?.Contains("GetProducts", StringComparison.Ordinal) == true);
        Assert.Contains(productsEndpoint.Metadata, metadata => metadata is EnableRateLimitingAttribute);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/products")).StatusCode);
        using var limited = await client.GetAsync("/api/v1/products");
        Assert.Equal((HttpStatusCode)429, limited.StatusCode);
        using var body = JsonDocument.Parse(await limited.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Openapi_document_includes_bearer_auth_examples_and_error_responses()
    {
        using var factory = new TestApplicationFactory();
        using var client = factory.CreateInitializedClient(authenticated: false);

        using var response = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("bearer", root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer").GetProperty("scheme").GetString());
        var operations = root.GetProperty("paths").GetProperty("/api/v1/products");
        Assert.True(operations.GetProperty("post").GetProperty("responses").TryGetProperty("409", out _));
        var skuExample = root.GetProperty("components").GetProperty("schemas").GetProperty("ProductRequest")
            .GetProperty("properties").GetProperty("sku").GetProperty("example").GetString();
        Assert.Equal("SKU-1001", skuExample);
    }

    private static object Request(string sku, string name, decimal price) => new
    {
        sku,
        name,
        description = "Test product",
        price
    };

    private sealed record ProductDto(Guid Id, string Sku, string Name, string? Description, decimal Price);
    private sealed record ProductPageDto(IReadOnlyList<ProductDto> Items, int Page, int PageSize, int TotalCount);
}
