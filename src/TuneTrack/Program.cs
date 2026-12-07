using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TuneTrack.Components;
using TuneTrack.Data;
using TuneTrack.Services.Analysis;
using TuneTrack.Services.Providers;
using TuneTrack.Services.Recommendations;
using TuneTrack.Services.Samples;

var builder = WebApplication.CreateBuilder(args);

// Honor Render / container PORT (0.0.0.0:$PORT, default 8080) without overriding explicit --urls or ASPNETCORE_URLS
var portEnv = Environment.GetEnvironmentVariable("PORT");
if (int.TryParse(portEnv, out int parsedPort) && parsedPort > 0)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{parsedPort}");
}
else if (string.IsNullOrWhiteSpace(builder.Configuration[WebHostDefaults.ServerUrlsKey]) &&
         string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) &&
         string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")))
{
    builder.WebHost.UseUrls("http://0.0.0.0:8080");
}

// Forwarded headers for TLS-terminating reverse proxies (e.g. Render)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.ForwardLimit = 2;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// HTTP Client & Memory Cache
builder.Services.AddHttpClient("MusicApi", client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("TuneTrack/1.0 (Educational Music Analytics)");
});
builder.Services.AddMemoryCache();

// Core TuneTrack Domain Services
builder.Services.AddSingleton<IDiversityScorer, DiversityScorer>();
builder.Services.AddSingleton<ISamplePlaylistService, SamplePlaylistService>();
builder.Services.AddSingleton<ITrackEnricherService, TrackEnricherService>();
builder.Services.AddSingleton<IRecommendationEngine, RecommendationEngine>();

// Modular Playlist Providers
builder.Services.AddSingleton<IPlaylistProvider, SpotifyPlaylistProvider>();
builder.Services.AddSingleton<IPlaylistProvider, AppleMusicPlaylistProvider>();
builder.Services.AddSingleton<IPlaylistProvider, YouTubeMusicPlaylistProvider>();

// Primary Application Service
builder.Services.AddScoped<IPlaylistService, PlaylistService>();

// Configure AppDbContext (PostgreSQL with In-Memory fallback when missing or unreachable)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
bool isPlaceholder = string.IsNullOrWhiteSpace(connectionString)
    || connectionString.Contains("YOUR_PASSWORD", StringComparison.OrdinalIgnoreCase)
    || connectionString.Contains("[PASSWORD]", StringComparison.OrdinalIgnoreCase)
    || connectionString.Contains("changeme", StringComparison.OrdinalIgnoreCase)
    || connectionString.Contains("<password>", StringComparison.OrdinalIgnoreCase);

Exception? postgresStartupError = null;
bool usePostgres = !isPlaceholder && TryConnectToPostgres(connectionString!, out postgresStartupError);

if (usePostgres)
{
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseNpgsql(connectionString, npgsqlOptions =>
            npgsqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(10),
                errorCodesToAdd: null)));
}
else
{
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseInMemoryDatabase("TuneTrackInMemory"));
}

var app = builder.Build();

// Log warning or apply migrations without crashing if the database is unreachable
if (isPlaceholder)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogWarning("PostgreSQL connection string is missing or contains placeholder credentials. Running in EF Core In-Memory fallback mode.");
}
else if (!usePostgres)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogWarning(postgresStartupError, "PostgreSQL database is unreachable at startup. Running in EF Core In-Memory fallback mode.");
}
else
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        db.Database.Migrate();
    }
    catch (Exception ex)
    {
        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Failed to apply database migrations on startup.");
    }
}

// Configure the HTTP request pipeline (must run ForwardedHeaders before other middleware behind TLS proxy).
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseWebSockets();
app.UseAntiforgery();

app.UseStaticFiles();
app.MapStaticAssets();
app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

static bool TryConnectToPostgres(string connStr, out Exception? error)
{
    try
    {
        var csb = new NpgsqlConnectionStringBuilder(connStr)
        {
            Timeout = 5
        };
        using var conn = new NpgsqlConnection(csb.ConnectionString);
        conn.Open();
        error = null;
        return true;
    }
    catch (Exception ex)
    {
        error = ex;
        return false;
    }
}
