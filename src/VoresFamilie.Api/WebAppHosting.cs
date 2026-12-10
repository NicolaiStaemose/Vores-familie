using Microsoft.AspNetCore.StaticFiles;

namespace VoresFamilie.Api;

/// <summary>
/// In Azure (App Service) there is only this one process, so the API also serves the published Blazor app from its
/// wwwroot. Locally and in Docker there is no wwwroot here, and the web app is served by its own container instead.
/// </summary>
public static class WebAppHosting
{
    public static bool HasWebApp(this WebApplication app) => app.Environment.WebRootFileProvider.GetFileInfo("index.html").Exists;

    public static void UseWebApp(this WebApplication app)
    {
        var types = new FileExtensionContentTypeProvider();
        types.Mappings[".dat"] = "application/octet-stream";
        types.Mappings[".blat"] = "application/octet-stream";
        types.Mappings[".webmanifest"] = "application/manifest+json";

        app.UseBlazorFrameworkFiles(); // _framework, using the precompressed .br/.gz files
        app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = types, OnPrepareResponse = KeepFresh });
    }

    public static void MapWebApp(this WebApplication app)
    {
        // An unknown API address must stay a 404, not turn into the app's start page.
        app.MapFallback("/api/{**rest}", () => Results.NotFound()).ExcludeFromDescription();
        app.MapFallbackToFile("index.html", new StaticFileOptions { OnPrepareResponse = KeepFresh });
    }

    // Apart from _framework (which Blazor names and caches itself) the files keep their names between versions, so the
    // browser must ask again every time (a cheap "not modified"), otherwise a new version never reaches the phone.
    private static void KeepFresh(StaticFileResponseContext ctx)
    {
        if (!ctx.Context.Request.Path.StartsWithSegments("/_framework"))
            ctx.Context.Response.Headers.CacheControl = "no-cache";
    }
}
