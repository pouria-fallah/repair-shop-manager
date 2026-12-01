using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace RepairShop.Tests;

public sealed class WebRoutingTests(WebApplicationFactory<Program> app) : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("/")]
    [InlineData("/customers")]
    [InlineData("/repairs")]
    [InlineData("/parts")]
    [InlineData("/reports")]
    [InlineData("/staff")]
    public async Task PrivatePagesRedirectAnonymousUsers(string path)
    {
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/login", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task LoginRendersRtlRazorFormWithAntiforgeryToken()
    {
        using var client = app.CreateClient();
        using var response = await client.GetAsync("/account/login", TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("lang=\"fa\" dir=\"rtl\"", html);
        Assert.Contains("__RequestVerificationToken", html);
        Assert.Contains("autocomplete=\"current-password\"", html);
    }

    [Fact]
    public async Task PostWithoutAntiforgeryTokenIsRejectedBeforeDatabaseAccess()
    {
        using var client = app.CreateClient();
        using var body = new FormUrlEncodedContent(new Dictionary<string, string> { ["Email"] = "student@example.test" });
        using var response = await client.PostAsync("/account/login", body, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
