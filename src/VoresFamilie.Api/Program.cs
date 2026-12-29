using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Scalar.AspNetCore;
using System.Net;
using Yarp.ReverseProxy.Forwarder;
using VoresFamilie.Api;
using VoresFamilie.Application;
using VoresFamilie.Domain;
using VoresFamilie.Infrastructure;

// `dotnet run --project src/VoresFamilie.Api -- generate-vapid` prints a key pair for push notifications and exits.
if (args.Contains("generate-vapid"))
{
    var (publicKey, privateKey) = WebPushSender.GenerateKeys();
    Console.WriteLine($"Push:PublicKey  = {publicKey}");
    Console.WriteLine($"Push:PrivateKey = {privateKey}");
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
// Enums are serialized as strings; say so in the contract so generated clients use string enums.
builder.Services.AddOpenApi(o => o.AddSchemaTransformer((schema, context, _) =>
{
    if (context.JsonTypeInfo.Type.IsEnum) schema.Type = Microsoft.OpenApi.JsonSchemaType.String;
    return Task.CompletedTask;
}));
builder.Services.AddInfrastructure(builder.Configuration);

// Google refresh tokens and cookies are encrypted with these keys; they must survive restarts.
// A folder: DataProtection:KeysPath (a volume in Docker) or Storage:DataPath/keys (Azure); otherwise the database on SQL Server.
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("VoresFamilie");
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (keysPath is null && DataFolder.From(builder.Configuration) is { } dataFolder)
    keysPath = Path.Combine(dataFolder, "keys");
if (keysPath is null && builder.Configuration["Database:Provider"] == "SqlServer")
    dataProtection.PersistKeysToDbContext<VoresFamilie.Infrastructure.AppDbContext>();
else
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath ?? Path.Combine(builder.Environment.ContentRootPath, "keys")));

builder.Services
    .AddIdentity<IdentityUser, IdentityRole>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Password.RequireDigit = false;
        o.Password.RequireLowercase = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireNonAlphanumeric = false;
    })
    .AddEntityFrameworkStores<VoresFamilie.Infrastructure.AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "vf.auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromDays(30);
    o.SlidingExpiration = true;
    // API: answer 401/403 instead of redirecting to a login page.
    o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});

var googleId = builder.Configuration["Authentication:Google:ClientId"];
var googleSecret = builder.Configuration["Authentication:Google:ClientSecret"];
var googleEnabled = !string.IsNullOrWhiteSpace(googleId) && !string.IsNullOrWhiteSpace(googleSecret);
if (googleEnabled)
{
    builder.Services.AddAuthentication().AddGoogle(o =>
    {
        o.ClientId = googleId!;
        o.ClientSecret = googleSecret!;
        o.CallbackPath = "/api/auth/google-signin";
        o.SignInScheme = IdentityConstants.ExternalScheme;
    });
}

// Development only: when DevFrontend:Url is set (see launchSettings.json), the API also serves the web app by forwarding everything
// that is not /api to the Web dev server. Page and API then share one origin, so ONE dev tunnel (docs/dev-tunnel.md)
// is enough to open the whole app on a phone.
var devFrontend = builder.Environment.IsDevelopment() ? builder.Configuration["DevFrontend:Url"] : null;
if (!string.IsNullOrEmpty(devFrontend)) builder.Services.AddHttpForwarder();

builder.Services.AddAuthorization();

// Only needed when the Web dev server runs on its own port (Visual Studio F5). In production everything is same-origin behind the proxy.
var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseCors();
app.UseExceptionMapping();
if (app.HasWebApp()) app.UseWebApp();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi("/api/openapi.json");
if (app.Environment.IsDevelopment())
    app.MapScalarApiReference("/scalar", o => o.WithOpenApiRoutePattern("/api/openapi.json").WithTitle("Vores familie API"));
app.MapGet("/healthz", () => Results.Ok("ok")).ExcludeFromDescription();
app.MapAuthEndpoints(googleEnabled);
app.MapFamilyEndpoints();
app.MapCalendarEndpoints();
app.MapDailyEndpoints();
app.MapHouseholdEndpoints();
app.MapPointEndpoints();
app.MapRewardEndpoints();
app.MapPushEndpoints();
if (app.HasWebApp()) app.MapWebApp();

if (!string.IsNullOrEmpty(devFrontend))
{
    var forwarder = app.Services.GetRequiredService<IHttpForwarder>();
    var client = new HttpMessageInvoker(new SocketsHttpHandler
    {
        UseProxy = false, AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.None, UseCookies = false,
    });
    // The pattern is spelled out because the default fallback skips paths that look like files (.js, .css, .wasm).
    app.MapFallback("/{**path}", async ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api")) { ctx.Response.StatusCode = StatusCodes.Status404NotFound; return; }
        var error = await forwarder.SendAsync(ctx, devFrontend, client);
        if (error != ForwarderError.None && !ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode = StatusCodes.Status502BadGateway;
            await ctx.Response.WriteAsync($"Web-projektet svarer ikke på {devFrontend}. Start det (F5 i Visual Studio), og opdater siden.");
        }
    }).ExcludeFromDescription();
}

// Skip DB setup when the OpenAPI build task starts the app only to read the document.
if (System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name != "GetDocument.Insider")
    await app.Services.InitializeDatabaseAsync();

app.Run();

public partial class Program;









