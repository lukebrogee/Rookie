using Microsoft.Extensions.Options;
using Rookie.Web.Components;
using Rookie.Web.Conversations;
using Rookie.Web.Formatting;
using Rookie.Web.Ollama;
using Rookie.Web.Sessions;

var builder = WebApplication.CreateBuilder(args);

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

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ISessionStore, InMemorySessionStore>();
builder.Services.AddSingleton<TitleGenerator>();
builder.Services.AddSingleton<ConversationService>();
builder.Services.AddSingleton<MarkdownRenderer>();

var app = builder.Build();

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
