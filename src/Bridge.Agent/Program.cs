using Bridge.Agent;
using Bridge.Application;
using Bridge.Connectors.Abstractions;
using Bridge.Connectors.Fake;
using Bridge.Domain;
using Bridge.Infrastructure;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSerilog((services, configuration) => configuration
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

var relayOptions = new RelayOptions();
builder.Configuration.GetSection("Relay").Bind(relayOptions);

builder.Services.AddBridgeInfrastructure(builder.Configuration);
builder.Services.AddBridgeApplication(relayOptions);

// Phase 0/1 wire fake connectors only. Real desktop connectors arrive in Phase 5/6 and get swapped
// in right here — nothing outside this file may know which implementation is in use.
builder.Services.AddSingleton<IChatConnector>(_ => new FakeChatConnector(ChatPlatform.Zalo));
builder.Services.AddSingleton<IChatConnector>(_ => new FakeChatConnector(ChatPlatform.Viber));

builder.Services.AddHostedService<Worker>();
builder.Services.AddHostedService<InboundWatcherService>();
builder.Services.AddHostedService<RelaySenderService>();

if (builder.Configuration.GetValue("Demo:Enabled", false))
{
    builder.Services.AddHostedService<DemoScenarioService>();
}

var host = builder.Build();
host.Run();
