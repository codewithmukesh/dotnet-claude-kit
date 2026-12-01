namespace ModularSlices.Catalog.Tests.Host;

/// <summary>Host-wide behaviour (rate limiting, security headers), checked through a public Catalog endpoint.</summary>
public sealed class ApiHostTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnyRequest_OverRateLimit_Returns429WithRetryAfter()
    {
        // Its own host with a tiny limit, on the same database; the shared host keeps the normal limit.
        await using var factory = new ApiFactory(fixture.ConnectionString, new Dictionary<string, string?>
        {
            ["RateLimiting:PermitLimit"] = "2",
            ["RateLimiting:Window"] = "00:01:00",
        });
        using var client = factory.AnonymousClient();
        var url = $"{CatalogApi.Products}/{Guid.CreateVersion7()}";

        using var first = await client.GetAsync(url, Ct);
        using var second = await client.GetAsync(url, Ct);
        using var third = await client.GetAsync(url, Ct);

        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.True(third.Headers.RetryAfter?.Delta > TimeSpan.Zero, "429 must say when to retry.");
        Assert.Equal("too-many-requests", await ProblemAssert.CodeAsync(third, Ct));
    }

    [Fact]
    public async Task AnyResponse_SendsSecurityHeaders()
    {
        using var client = fixture.Factory.AnonymousClient();

        using var response = await client.GetAsync($"{CatalogApi.Products}/{Guid.CreateVersion7()}", Ct);

        Assert.Equal("nosniff", string.Join(',', response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", string.Join(',', response.Headers.GetValues("X-Frame-Options")));
        Assert.Contains("default-src 'none'", string.Join(',', response.Headers.GetValues("Content-Security-Policy")), StringComparison.Ordinal);
    }
}
