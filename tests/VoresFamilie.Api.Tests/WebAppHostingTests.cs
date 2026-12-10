using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace VoresFamilie.Api.Tests;

/// <summary>The one-process hosting used in Azure: the API also serves the published web app from wwwroot.</summary>
public sealed class WebAppHostingTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("vf-web-").FullName;
    private readonly ApiFactory _api = new();
    private readonly WebApplicationFactory<Program> _factory;

    public WebAppHostingTests()
    {
        File.WriteAllText(Path.Combine(_root, "index.html"), "<title>app</title>");
        File.WriteAllText(Path.Combine(_root, "service-worker.js"), "// worker");
        Directory.CreateDirectory(Path.Combine(_root, "_framework"));
        File.WriteAllBytes(Path.Combine(_root, "_framework", "app.wasm"), [0, 97, 115, 109]);
        _factory = _api.WithWebHostBuilder(b => b.UseSetting(WebHostDefaults.WebRootKey, _root));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/min-side")]
    [InlineData("/mere/notifikationer")]
    public async Task App_addresses_return_the_start_page_and_are_not_cached(string path)
    {
        var response = await _factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<title>app</title>", await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task Files_of_the_web_app_are_served()
    {
        var client = _factory.CreateClient();

        var wasm = await client.GetAsync("/_framework/app.wasm");
        var worker = await client.GetAsync("/service-worker.js");

        Assert.Equal("application/wasm", wasm.Content.Headers.ContentType?.MediaType);
        Assert.True(worker.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task Api_addresses_are_not_replaced_by_the_start_page()
    {
        var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/findes-ikke")).StatusCode);
        Assert.Equal("\"ok\"", await client.GetStringAsync("/healthz"));
    }

    public void Dispose()
    {
        _factory.Dispose();
        _api.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }
}
