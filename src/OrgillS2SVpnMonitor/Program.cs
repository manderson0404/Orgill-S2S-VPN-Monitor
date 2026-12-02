using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OrgillS2SVpnMonitor.Components;
using OrgillS2SVpnMonitor.Data;
using OrgillS2SVpnMonitor.Options;
using OrgillS2SVpnMonitor.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.Configure<FmcOptions>(builder.Configuration.GetSection(FmcOptions.SectionName));
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
builder.Services.Configure<AppInfoOptions>(builder.Configuration.GetSection(AppInfoOptions.SectionName));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Host=localhost;Port=5432;Database=vpnmonitor;Username=vpnmonitor;Password=changeme";

builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddHttpClient<FmcApiClient>((sp, client) =>
{
    var fmc = sp.GetRequiredService<IOptions<FmcOptions>>().Value;
    if (!string.IsNullOrWhiteSpace(fmc.BaseUrl))
    {
        client.BaseAddress = new Uri(fmc.BaseUrl.TrimEnd('/'));
    }
    client.Timeout = TimeSpan.FromSeconds(30);
}).ConfigurePrimaryHttpMessageHandler(sp =>
{
    var fmc = sp.GetRequiredService<IOptions<FmcOptions>>().Value;
    var handler = new HttpClientHandler();
    if (fmc.IgnoreSslErrors)
    {
        handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
    }
    return handler;
});

builder.Services.AddSingleton<EmailAlertService>();
builder.Services.AddSingleton<VpnMonitorService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<VpnMonitorService>());

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
