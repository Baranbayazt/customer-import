using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using CustomerImport.IntegrationTests.Fixtures;
using CustomerImport.IntegrationTests.Imports;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace CustomerImport.IntegrationTests.Security;

public sealed class CapturingSink : ILogEventSink
{
    public ConcurrentQueue<LogEvent> Events { get; } = new();

    public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
}

public sealed class CapturingLogApiFactory : ApiFactory
{
    public CapturingSink Sink { get; } = new();

    protected override void ConfigureServices(IServiceCollection services) => services.AddSingleton<ILogEventSink>(Sink);
}

/// <summary>T097: a full import of the sample file must not put personal data into the logs (KVKK).</summary>
public partial class LogPrivacyTests(CapturingLogApiFactory factory) : IClassFixture<CapturingLogApiFactory>
{
    [GeneratedRegex(@"^[^,]*,[^,]*,(?:""[^""]*""|[^,]*),(?<nid>[^,]*),(?<email>[^,]*),(?<phone>[^,]*),")]
    private static partial Regex PersonalFields();

    [Fact]
    public async Task Import_logs_carry_job_identifiers_but_no_national_id_email_or_phone()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csv = await File.ReadAllTextAsync(SampleFileTests.SamplePath());
        var personal = csv.Split('\n').Skip(1)
            .Select(line => PersonalFields().Match(line))
            .Where(m => m.Success)
            .SelectMany(m => new[] { m.Groups["nid"].Value, m.Groups["email"].Value.ToLowerInvariant(), m.Groups["phone"].Value })
            .Where(value => value.Length >= 7)
            .ToHashSet();

        var job = await factory.UploadAndWaitAsync(client, csv);

        var events = factory.Sink.Events.ToList();
        var text = string.Join('\n', events.Select(e => e.RenderMessage() + " " + string.Join(' ', e.Properties.Values)));
        personal.Count.ShouldBeGreaterThan(20_000);
        personal.Where(value => text.Contains(value, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();

        var reference = job.GetProperty("referenceNo").GetString()!;
        var lifecycle = events.Where(e => e.Properties.TryGetValue("ReferenceNo", out var r) && r.ToString().Trim('"') == reference)
            .Select(e => e.MessageTemplate.Text).ToList();
        lifecycle.ShouldContain(t => t.Contains("accepted", StringComparison.Ordinal));
        lifecycle.ShouldContain(t => t.Contains("started", StringComparison.Ordinal));
        lifecycle.ShouldContain(t => t.Contains("finished", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Every_request_gets_one_log_line_with_its_status()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        await client.GetAsync("/api/v1/imports");

        factory.Sink.Events.ShouldContain(e => e.MessageTemplate.Text.Contains("responded", StringComparison.Ordinal)
            && e.Properties.ContainsKey("StatusCode") && e.Properties["StatusCode"].ToString() == "200");
    }
}
