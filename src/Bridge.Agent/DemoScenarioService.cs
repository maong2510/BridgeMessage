using System.Diagnostics;
using Bridge.Application.Abstractions;
using Bridge.Connectors.Abstractions;
using Bridge.Connectors.Fake;
using Bridge.Domain;
using Bridge.Infrastructure;

namespace Bridge.Agent;

/// <summary>
/// Drives the Phase 1 acceptance scenario through the real host: same DI graph, same router, same
/// sender, same queue as production — only the connectors are fake. Running it inside the host is the
/// point; a standalone script that news up the classes would prove nothing about the wiring.
///
/// Enabled by configuration (<c>Demo:Enabled</c>) and off by default. Phases 5/6 replace the fake
/// connectors with the real ones, at which point this service simply never runs.
/// </summary>
public sealed class DemoScenarioService(
    IChatConnectorRegistry connectors,
    IServiceScopeFactory scopeFactory,
    IHostApplicationLifetime lifetime) : BackgroundService
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private readonly List<string> _failures = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var zalo = (FakeChatConnector)connectors.Get(ChatPlatform.Zalo);
        var viber = (FakeChatConnector)connectors.Get(ChatPlatform.Viber);

        using (var scope = scopeFactory.CreateScope())
        {
            var demo = await scope.ServiceProvider.GetRequiredService<DemoSeeder>()
                .EnsureSeededAsync(stoppingToken);

            zalo.AddConversation(DemoSeeder.ZaloExternalId, DemoSeeder.ZaloDisplayName);
            viber.AddConversation(DemoSeeder.ViberExternalId, DemoSeeder.ViberDisplayName);

            Console.WriteLine();
            Console.WriteLine("=== DEMO FAKE BRIDGE =========================================");
            Console.WriteLine($"Tenant   : {DemoSeeder.TenantCode} ({demo.TenantId})");
            Console.WriteLine($"Zalo     : {DemoSeeder.ZaloDisplayName} ({demo.Zalo.Id})");
            Console.WriteLine($"Viber    : {DemoSeeder.ViberDisplayName} ({demo.Viber.Id})");
            Console.WriteLine($"Mapping  : two-way ({demo.Mapping.Id})");
            Console.WriteLine("==============================================================");
        }

        await Step1ZaloToViberAsync(zalo, viber, stoppingToken);
        await Step2ViberToZaloAsync(zalo, viber, stoppingToken);
        await Step3NoLoopAsync(zalo, viber, stoppingToken);
        await Step4DuplicateAsync(zalo, viber, stoppingToken);

        Console.WriteLine();
        if (_failures.Count == 0)
        {
            Console.WriteLine("DEMO PASSED - 4/4 checks");
        }
        else
        {
            Console.WriteLine($"DEMO FAILED - {_failures.Count} check(s):");
            _failures.ForEach(f => Console.WriteLine($"  - {f}"));
            Environment.ExitCode = 1;
        }
        Console.WriteLine();

        lifetime.StopApplication();
    }

    private async Task Step1ZaloToViberAsync(FakeChatConnector zalo, FakeChatConnector viber, CancellationToken ct)
    {
        zalo.InjectInbound(Message(ChatPlatform.Zalo, DemoSeeder.ZaloExternalId, DemoSeeder.ZaloDisplayName,
            "zalo-msg-1", "Minh", "Hello"));

        var delivered = await WaitForSendAsync(viber, 1, ct);
        Report("1. Zalo -> Viber", delivered?.Text, "[ZALO] Minh\nHello");
    }

    private async Task Step2ViberToZaloAsync(FakeChatConnector zalo, FakeChatConnector viber, CancellationToken ct)
    {
        viber.InjectInbound(Message(ChatPlatform.Viber, DemoSeeder.ViberExternalId, DemoSeeder.ViberDisplayName,
            "viber-msg-1", "Lan", "Chao Minh"));

        var delivered = await WaitForSendAsync(zalo, 1, ct);
        Report("2. Viber -> Zalo", delivered?.Text, "[VIBER] Lan\nChao Minh");
    }

    private async Task Step3NoLoopAsync(FakeChatConnector zalo, FakeChatConnector viber, CancellationToken ct)
    {
        // What the bridge itself just typed into Viber, read back off the Viber window.
        var before = viber.SentMessages.Count;
        zalo.InjectInbound(Message(ChatPlatform.Zalo, DemoSeeder.ZaloExternalId, DemoSeeder.ZaloDisplayName,
            "zalo-msg-2", "BridgeZalo", "[VIBER] Lan\nChao Minh", sentByBridge: true));

        await Task.Delay(TimeSpan.FromMilliseconds(750), ct);
        ReportCount("3. Bridge message does not loop", viber.SentMessages.Count, before);
    }

    private async Task Step4DuplicateAsync(FakeChatConnector zalo, FakeChatConnector viber, CancellationToken ct)
    {
        var before = viber.SentMessages.Count;
        zalo.InjectInbound(Message(ChatPlatform.Zalo, DemoSeeder.ZaloExternalId, DemoSeeder.ZaloDisplayName,
            "zalo-msg-1", "Minh", "Hello"));

        await Task.Delay(TimeSpan.FromMilliseconds(750), ct);
        ReportCount("4. Duplicate inbound is not resent", viber.SentMessages.Count, before);
    }

    private static IncomingChatMessage Message(
        ChatPlatform platform, string conversationId, string conversationName,
        string messageId, string sender, string text, bool sentByBridge = false) =>
        new(platform, conversationId, conversationName, messageId, sender.ToLowerInvariant(), sender,
            sentByBridge, ChatMessageType.Text, text, DateTimeOffset.UtcNow);

    private static async Task<SendTextRequest?> WaitForSendAsync(
        FakeChatConnector connector, int expectedNew, CancellationToken ct)
    {
        var target = connector.SentMessages.Count + expectedNew;
        var sw = Stopwatch.StartNew();

        while (sw.Elapsed < Timeout)
        {
            var sent = connector.SentMessages;
            if (sent.Count >= target)
            {
                return sent.Last();
            }
            await Task.Delay(50, ct);
        }

        return null;
    }

    private void Report(string step, string? actual, string expected)
    {
        var ok = actual == expected;
        Console.WriteLine();
        Console.WriteLine($"{step}: {(ok ? "PASS" : "FAIL")}");
        Console.WriteLine($"  expected: {Show(expected)}");
        Console.WriteLine($"  actual  : {Show(actual)}");
        if (!ok)
        {
            _failures.Add(step);
        }
    }

    private void ReportCount(string step, int actual, int expected)
    {
        var ok = actual == expected;
        Console.WriteLine();
        Console.WriteLine($"{step}: {(ok ? "PASS" : "FAIL")}");
        Console.WriteLine($"  destination send count expected {expected}, actual {actual}");
        if (!ok)
        {
            _failures.Add(step);
        }
    }

    private static string Show(string? text) =>
        text is null ? "<nothing delivered>" : text.Replace("\n", "\\n");
}
