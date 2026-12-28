using Microsoft.Extensions.Options;
using Rookie.Web.Components;
using Rookie.Web.Configuration;
using Rookie.Web.Conversations;
using Rookie.Web.Formatting;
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
builder.Services.AddSingleton<ISessionStore, InMemorySessionStore>();
builder.Services.AddSingleton<TitleGenerator>();
builder.Services.AddSingleton<ConversationService>();
builder.Services.AddSingleton<MarkdownRenderer>();

var app = builder.Build();

app.Logger.LogInformation(
    "Web search is {State}",
    app.Services.GetRequiredService<IWebSearchClient>().IsConfigured ? "on" : "off: no WebSearch__ApiKey was found");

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
