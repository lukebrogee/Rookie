using Microsoft.Extensions.Options;
using Rookie.Web.Components;
using Rookie.Web.Configuration;
using Rookie.Web.Conversations;
using Npgsql;
using Rookie.Web.Database;
using Rookie.Web.Formatting;
using Rookie.Web.Memories;
using Rookie.Web.ModelUpdates;
using Rookie.Web.Ollama;
using Rookie.Web.Sessions;
using Rookie.Web.WebSearch;

var builder = WebApplication.CreateBuilder(args);

// Secrets come from .env when running from source. Real environment variables still win.
builder.Configuration
    .AddInMemoryCollection(DotEnvFile.Read(Path.Combine(builder.Environment.ContentRootPath, ".env")))
    .AddEnvironmentVariables();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    // Allow long pasted messages (the default limit is 32 KB).
    .AddHubOptions(options => options.MaximumReceiveMessageSize = 1024 * 1024);

builder.Services.Configure<OllamaOptions>(builder.Configuration.GetSection(OllamaOptions.SectionName));

builder.Services.AddSingleton<IOllamaClient>(services =>
{
    var options = services.GetRequiredService<IOptions<OllamaOptions>>();
    var http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
    {
        BaseAddress = new Uri(options.Value.BaseUrl.TrimEnd('/') + "/"),
        Timeout = TimeSpan.FromMinutes(options.Value.TimeoutMinutes),
    };
    return new OllamaClient(http, options);
});

builder.Services.Configure<WebSearchOptions>(builder.Configuration.GetSection(WebSearchOptions.SectionName));
builder.Services.Configure<AssistantOptions>(builder.Configuration.GetSection(AssistantOptions.SectionName));

// Read at startup, so a missing file stops the app instead of leaving Rookie without a description.
var instructions = File.ReadAllText(Path.Combine(builder.Environment.ContentRootPath, "Instructions", "rookie.md"));
builder.Services.PostConfigure<AssistantOptions>(options => options.Instructions = instructions.Trim());

builder.Services.AddSingleton<IWebSearchClient>(services =>
{
    var options = services.GetRequiredService<IOptions<WebSearchOptions>>();
    var http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
    {
        BaseAddress = new Uri(options.Value.BaseUrl.TrimEnd('/') + "/"),
        Timeout = TimeSpan.FromSeconds(20),
    };
    return new TavilySearchClient(http, options);
});

builder.Services.AddSingleton(TimeProvider.System);
// Chats are kept in PostgreSQL, so Rookie does not start without a connection string.
var connectionString = builder.Configuration["Database:ConnectionString"];
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Database__ConnectionString is not set. See docs/database.md.");
}

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<ISessionStore, PostgresSessionStore>();

builder.Services.AddSingleton<TitleGenerator>();
builder.Services.AddSingleton<IMemoryStore, PostgresMemoryStore>();
builder.Services.AddSingleton<MemoryExtractor>();
builder.Services.AddSingleton<MemoryService>();
builder.Services.AddSingleton<ConversationService>();
builder.Services.AddSingleton<ModelUpdateService>();
builder.Services.AddSingleton<MarkdownRenderer>();

var app = builder.Build();

app.Logger.LogInformation(
    "Web search is {State}",
    app.Services.GetRequiredService<IWebSearchClient>().IsConfigured ? "on" : "off: no WebSearch__ApiKey was found");

// Tried once now, so a wrong connection string shows in the log straight away.
try
{
    await app.Services.GetRequiredService<ISessionStore>().ListAsync();
    app.Logger.LogInformation("Chats are saved in PostgreSQL");
}
catch (SessionStoreException ex)
{
    app.Logger.LogError("The database cannot be used: {Reason}", ex.InnerException?.Message);
}

// Says only whether a last name is set, so the name stays out of the log.
var userName = app.Services.GetRequiredService<IOptions<AssistantOptions>>().Value.UserName;
if (userName.Trim().Contains(' '))
{
    app.Logger.LogInformation("The user's last name is removed from search queries");
}
else
{
    app.Logger.LogWarning(
        "Assistant__UserName has no last name: searches are only filtered for names saved in memory");
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// Rookie is served over plain HTTP on the home network, so there is no HTTPS redirect.
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
