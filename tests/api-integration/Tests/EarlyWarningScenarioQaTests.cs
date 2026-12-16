using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiIntegrationTests.Infrastructure;
using backend.Data;
using backend.DTOs;
using backend.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace ApiIntegrationTests.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class EarlyWarningScenarioQaTests : IAsyncLifetime
{
    private const string DefaultValidAiResponse = """
        {"summary":"The warning rate increased across consecutive windows.","hypotheses":["A gradual mechanical degradation may be occurring."],"recommendedChecks":["Inspect vibration sensor readings."],"dataLimitations":[]}
        """;

    private readonly ApiTestFactory _factory;
    private readonly HttpClient _client;
    private readonly ITestOutputHelper _output;

    public EarlyWarningScenarioQaTests(ApiTestFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _output = output;
    }

    public async Task InitializeAsync()
    {
        _factory.AiStub.SetStatusCode(HttpStatusCode.OK);
        _factory.AiStub.SetResponse(DefaultValidAiResponse);
        await _factory.ResetStateAsync();
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        return Task.CompletedTask;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task NormalOperationScenario_DoesNotOpenEarlyWarningEpisode(int seed)
    {
        var run = await GenerateScenarioAsync(
            "normal",
            seed: seed,
            machine: "press-01",
            startUtc: $"2026-02-0{seed}T08:00:00Z");

        await PostAllEventsAsync(_client, run.Events);

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        Assert.NotNull(episodes);
        Assert.DoesNotContain(episodes, e => e.MachineId == "press-01");
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public async Task ShortWarnSpikeScenario_DoesNotOpenEarlyWarningEpisode(int seed)
    {
        var run = await GenerateScenarioAsync(
            "warn-spike",
            seed: seed,
            machine: "cnc-03",
            startUtc: $"2026-03-0{seed}T08:00:00Z");

        await PostAllEventsAsync(_client, run.Events);

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        Assert.NotNull(episodes);
        Assert.DoesNotContain(episodes, e => e.MachineId == "cnc-03");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(14)]
    public async Task GradualDegradationScenario_DetectsBeforeFirstError_WithLeadTimeSeedAndRuleVersion(int seed)
    {
        var run = await GenerateScenarioAsync(
            "gradual-degradation",
            seed: seed,
            machine: "press-01",
            startUtc: $"2026-04-{seed:00}T08:00:00Z");

        Assert.NotNull(run.FirstErrorAt);
        await PostAllEventsAsync(_client, run.Events);

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var episode = Assert.Single(episodes!, e => e.MachineId == "press-01");

        Assert.Equal("OPEN", episode.Status);
        Assert.Equal("1.0", episode.RuleVersion);

        var leadTimeSeconds = (int)(run.FirstErrorAt!.Value - episode.DetectedAt).TotalSeconds;
        _output.WriteLine(
            $"gradual-degradation seed={seed} ruleVersion={episode.RuleVersion} leadTimeSeconds={leadTimeSeconds} episodeId={episode.EpisodeId}");
        Assert.True(leadTimeSeconds > 0, $"Expected positive lead time before firstError, got {leadTimeSeconds}s.");

        var sentIds = run.Events
            .Where(e => e.MachineId == "press-01")
            .ToDictionary(e => e.EventId, StringComparer.Ordinal);
        Assert.NotEmpty(episode.SourceEventIds);
        Assert.Equal(episode.SourceEventIds.Count, episode.SourceEventIds.Distinct(StringComparer.Ordinal).Count());
        Assert.All(episode.SourceEventIds, id =>
        {
            Assert.True(sentIds.ContainsKey(id), $"Source eventId '{id}' was not present in input events.");
            Assert.Equal("WARN", sentIds[id].Severity);
        });

        var reports = await WaitForReportsAsync(_client, episode.EpisodeId, minCount: 2);
        Assert.True(reports.Count >= 2);
        Assert.Equal(Enumerable.Range(1, reports.Count), reports.Select(r => r.Version));
        Assert.All(reports, r =>
        {
            Assert.Equal("READY", r.Status);
            Assert.False(string.IsNullOrWhiteSpace(r.Summary));
        });
    }

    [Fact]
    public async Task DuplicateEvents_Return409_AndDoNotDistortWindowCountsOrSourceEvents()
    {
        var machine = $"dup-qa-{Guid.NewGuid():N}";
        var duplicateEvents = new List<object>();

        for (var minute = 0; minute < 5; minute++)
        {
            var ev = new
            {
                eventId = $"dup-base-{minute}-{Guid.NewGuid():N}",
                machineId = machine,
                timestamp = $"2026-05-01T08:0{minute}:10Z",
                severity = "WARN",
                code = "TEMP_HIGH",
                message = "Baseline warning."
            };
            duplicateEvents.Add(ev);
            var created = await _client.PostAsJsonAsync("/api/events", ev);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        // Single elevated window (4 WARNs) + duplicate replays must not be counted as 2 elevated windows.
        for (var i = 0; i < 4; i++)
        {
            var ev = new
            {
                eventId = $"dup-elev-{i}-{Guid.NewGuid():N}",
                machineId = machine,
                timestamp = $"2026-05-01T08:05:{10 + i * 10:00}Z",
                severity = "WARN",
                code = "TEMP_HIGH",
                message = "Elevated window warning."
            };
            duplicateEvents.Add(ev);
            var created = await _client.PostAsJsonAsync("/api/events", ev);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        foreach (var dup in duplicateEvents)
        {
            var replay = await _client.PostAsJsonAsync("/api/events", dup);
            Assert.Equal(HttpStatusCode.Conflict, replay.StatusCode);
        }

        await PostRawAsync(_client, machine, "2026-05-01T08:06:00Z", "INFO");

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        Assert.DoesNotContain(episodes!, e => e.MachineId == machine);
    }

    [Fact]
    public async Task InsufficientHistoryOrDataGap_MarksEpisodeInsufficientData_AndFlagsAiHypotheses()
    {
        var machine = $"gap-qa-{Guid.NewGuid():N}";

        // Only 4 baseline windows before 2 elevated windows (6m total span, < 5 complete baseline windows).
        for (var minute = 0; minute < 4; minute++)
            await PostRawAsync(_client, machine, $"2026-05-10T08:0{minute}:15Z", "WARN");

        for (var minute = 4; minute < 6; minute++)
            for (var second = 5; second < 45; second += 10)
                await PostRawAsync(_client, machine, $"2026-05-10T08:0{minute}:{second:00}Z", "WARN");

        await PostRawAsync(_client, machine, "2026-05-10T08:06:00Z", "INFO");

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var episode = Assert.Single(episodes!, e => e.MachineId == machine);
        Assert.Equal("INSUFFICIENT_DATA", episode.Status);

        var reports = await WaitForReportsAsync(_client, episode.EpisodeId, minCount: 1);
        var report = Assert.Single(reports);
        Assert.Equal("READY", report.Status);
        Assert.StartsWith("Insufficient data to confirm degradation.", report.Summary, StringComparison.Ordinal);
        Assert.NotEmpty(report.DataLimitations);
        Assert.All(report.Hypotheses, h => Assert.StartsWith("Unconfirmed hypothesis:", h, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("not valid json")]
    [InlineData("""{"summary":"ok","hypotheses":[],"recommendedChecks":[]}""")]
    [InlineData("""{"summary":"ok","hypotheses":[],"recommendedChecks":[],"dataLimitations":[],"metrics":{"baseline":99}}""")]
    [InlineData("""{"summary":"ok","hypotheses":"must-be-array","recommendedChecks":[],"dataLimitations":[]}""")]
    [InlineData("""{"summary":"   ","hypotheses":[],"recommendedChecks":[],"dataLimitations":[]}""")]
    public async Task InvalidAiResponses_AreRejected_AndBackendFactsRemainUntouched(string invalidPayload)
    {
        _factory.AiStub.SetResponse(invalidPayload);
        var machine = $"bad-ai-{Guid.NewGuid():N}";
        for (var minute = 0; minute < 5; minute++)
            await PostRawAsync(_client, machine, $"2026-06-01T08:0{minute}:10Z", "WARN");
        for (var minute = 5; minute < 7; minute++)
            for (var second = 5; second < 55; second += 10)
                await PostRawAsync(_client, machine, $"2026-06-01T08:0{minute}:{second:00}Z", "WARN");
        await PostRawAsync(_client, machine, "2026-06-01T08:07:00Z", "INFO");

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var episode = Assert.Single(episodes!, e => e.MachineId == machine);
        Assert.Equal("OPEN", episode.Status);
        Assert.Equal(1m, episode.BaselineWarnAverage);
        Assert.Equal(3m, episode.Threshold);

        var reports = await WaitForReportsAsync(_client, episode.EpisodeId, minCount: 1);
        var report = Assert.Single(reports);
        Assert.Equal("GENERATION_FAILED", report.Status);
        Assert.Null(report.Summary);
        Assert.Empty(report.Hypotheses);
        Assert.Empty(report.RecommendedChecks);
        Assert.False(string.IsNullOrWhiteSpace(report.ErrorMessage));
    }

    [Fact]
    public async Task ValidAiText_CannotAlterBackendComputedFacts()
    {
        _factory.AiStub.SetResponse("""
            {
              "summary": "Claimed baseline 999 and threshold 1000 for machine fake-99.",
              "hypotheses": ["Possible bearing wear on press-01."],
              "recommendedChecks": ["Inspect temperature sensor."],
              "dataLimitations": ["Synthetic log data only."]
            }
            """);

        var run = await GenerateScenarioAsync("gradual-degradation", seed: 5, machine: "press-01", startUtc: "2026-07-01T08:00:00Z");
        await PostAllEventsAsync(_client, run.Events);

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var episode = Assert.Single(episodes!);
        var sentIds = run.Events.Where(e => e.MachineId == "press-01").Select(e => e.EventId).ToHashSet(StringComparer.Ordinal);

        Assert.Equal("press-01", episode.MachineId);
        Assert.NotNull(episode.BaselineWarnAverage);
        Assert.NotNull(episode.Threshold);
        Assert.NotEqual(999m, episode.BaselineWarnAverage);
        Assert.NotEqual(1000m, episode.Threshold);
        Assert.InRange(episode.BaselineWarnAverage!.Value, 0m, 5m);
        Assert.Equal(
            Math.Max(episode.BaselineWarnAverage.Value + 2m, episode.BaselineWarnAverage.Value * 1.5m),
            episode.Threshold!.Value);
        Assert.All(episode.SourceEventIds, id => Assert.Contains(id, sentIds));

        var reports = await WaitForReportsAsync(_client, episode.EpisodeId, minCount: 1);
        Assert.All(reports, r => Assert.Equal("READY", r.Status));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.EarlyWarningReports.AsNoTracking()
            .Where(r => r.EpisodeId == episode.EpisodeId)
            .OrderBy(r => r.Version)
            .FirstAsync();
        using var evidence = JsonDocument.Parse(stored.EvidenceJson);
        Assert.Equal("press-01", evidence.RootElement.GetProperty("machineId").GetString());
    }

    [Fact]
    public async Task AiProviderHttp503_MarksReportFailedWithoutBlockingCriticalAlerts()
    {
        _factory.AiStub.SetStatusCode(HttpStatusCode.ServiceUnavailable);
        _factory.AiStub.SetResponse("""{"error":"upstream unavailable"}""");

        var run = await GenerateScenarioAsync("gradual-degradation", seed: 6, machine: "press-01", startUtc: "2026-07-15T08:00:00Z");
        await PostAllEventsAsync(_client, run.Events);

        var criticalId = $"ai-503-crit-{Guid.NewGuid():N}";
        var critResp = await _client.PostAsJsonAsync("/api/events", new
        {
            eventId = criticalId,
            machineId = "press-01",
            timestamp = "2026-07-15T08:25:00Z",
            severity = "CRITICAL",
            code = "OVERHEAT_SHUTDOWN",
            message = "Critical event during AI HTTP 503 outage."
        });
        Assert.Equal(HttpStatusCode.Created, critResp.StatusCode);

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var episode = Assert.Single(episodes!, e => e.MachineId == "press-01");
        var reports = await WaitForReportsAsync(_client, episode.EpisodeId, minCount: 1);
        Assert.All(reports, r =>
        {
            Assert.Equal("GENERATION_FAILED", r.Status);
            Assert.Null(r.Summary);
            Assert.False(string.IsNullOrWhiteSpace(r.ErrorMessage));
        });

        var delivered = await WaitForAlertAsync(_client, criticalId,
            a => a.DeliveryStatus == AlertDeliveryStatus.SENT);
        Assert.Equal("ERROR_CRITICAL", delivered.RuleName);
    }

    [Fact]
    public async Task MissingAiConfiguration_SetsUnavailableWithoutBlockingCriticalAlerts()
    {
        using var unconfiguredFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Ai:Endpoint", "");
            builder.UseSetting("Ai:Model", "");
            builder.UseSetting("Ai:ApiKey", "");
        });
        using var client = unconfiguredFactory.CreateClient();

        var run = await GenerateScenarioAsync("gradual-degradation", seed: 8, machine: "press-01", startUtc: "2026-08-01T08:00:00Z");
        await PostAllEventsAsync(client, run.Events);

        var criticalId = $"unconfigured-ai-crit-{Guid.NewGuid():N}";
        var critResp = await client.PostAsJsonAsync("/api/events", new
        {
            eventId = criticalId,
            machineId = "press-01",
            timestamp = "2026-08-01T08:20:00Z",
            severity = "CRITICAL",
            code = "OVERHEAT_SHUTDOWN",
            message = "Critical event with unconfigured AI."
        });
        Assert.Equal(HttpStatusCode.Created, critResp.StatusCode);

        var episodes = await client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var episode = Assert.Single(episodes!);
        var reports = await WaitForReportsAsync(client, episode.EpisodeId, minCount: 1);
        Assert.All(reports, r =>
        {
            Assert.Equal("UNAVAILABLE", r.Status);
            Assert.Null(r.Summary);
        });

        var delivered = await WaitForAlertAsync(client, criticalId,
            a => a.DeliveryStatus == AlertDeliveryStatus.SENT);
        Assert.Equal("ERROR_CRITICAL", delivered.RuleName);
    }

    [Fact]
    public async Task EpisodeAndVersionedReports_SurviveApiHostRestart()
    {
        var run = await GenerateScenarioAsync("gradual-degradation", seed: 9, machine: "lathe-02", startUtc: "2026-09-01T08:00:00Z");
        await PostAllEventsAsync(_client, run.Events);

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var episode = Assert.Single(episodes!);
        var beforeRestart = await WaitForReportsAsync(_client, episode.EpisodeId, minCount: 2);
        Assert.True(beforeRestart.Count >= 2);

        await using var restartedFactory = ApiTestFactory.ForConnectionString(_factory.ConnectionString);
        await restartedFactory.InitializeAsync();
        using var restartedClient = restartedFactory.CreateClient();

        var afterEpisode = await restartedClient.GetFromJsonAsync<EarlyWarningDto>(
            $"/api/early-warnings/{episode.EpisodeId}", ApiTestFactory.JsonOptions);
        var afterReports = await restartedClient.GetFromJsonAsync<List<EarlyWarningReportDto>>(
            $"/api/early-warnings/{episode.EpisodeId}/reports", ApiTestFactory.JsonOptions);
        var reportV1 = await restartedClient.GetFromJsonAsync<EarlyWarningReportDto>(
            $"/api/early-warnings/{episode.EpisodeId}/reports/1", ApiTestFactory.JsonOptions);

        Assert.NotNull(afterEpisode);
        Assert.NotNull(afterReports);
        Assert.NotNull(reportV1);
        Assert.Equal(episode.SourceEventIds, afterEpisode.SourceEventIds);
        Assert.Equal(beforeRestart.Select(r => r.Version), afterReports.Select(r => r.Version));
        Assert.Equal(beforeRestart[0].Summary, reportV1.Summary);
    }

    private sealed record GeneratedEvent(
        string EventId,
        string MachineId,
        DateTime Timestamp,
        string Severity,
        string Code,
        string Message);

    private sealed record GeneratedScenario(
        int Seed,
        IReadOnlyList<GeneratedEvent> Events,
        DateTime? FirstErrorAt);

    private static async Task<GeneratedScenario> GenerateScenarioAsync(
        string scenarioName,
        int seed,
        string machine,
        string startUtc,
        string warnCode = "TEMP_HIGH")
    {
        var scriptPath = FindRepoFile("tools", "event-generator", "generate_events.py");
        var pythonExe = ResolvePythonExecutable();
        var tempDir = Directory.CreateTempSubdirectory("csp-ew-qa-");
        try
        {
            var eventsPath = Path.Combine(tempDir.FullName, "events.json");
            var truthPath = Path.Combine(tempDir.FullName, "truth.json");

            var psi = new ProcessStartInfo
            {
                FileName = pythonExe,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            psi.ArgumentList.Add(scriptPath);
            psi.ArgumentList.Add("--scenario");
            psi.ArgumentList.Add(scenarioName);
            psi.ArgumentList.Add("--seed");
            psi.ArgumentList.Add(seed.ToString(CultureInfo.InvariantCulture));
            psi.ArgumentList.Add("--machine");
            psi.ArgumentList.Add(machine);
            psi.ArgumentList.Add("--warn-code");
            psi.ArgumentList.Add(warnCode);
            psi.ArgumentList.Add("--start");
            psi.ArgumentList.Add(startUtc);
            psi.ArgumentList.Add("-o");
            psi.ArgumentList.Add(eventsPath);
            psi.ArgumentList.Add("--ground-truth");
            psi.ArgumentList.Add(truthPath);

            using var process = Process.Start(psi)
                ?? throw new InvalidOperationException("Failed to start python generator process.");
            var stderrTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            var stderr = await stderrTask;
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"Generator exited with {process.ExitCode}: {stderr}");

            using var eventsDoc = JsonDocument.Parse(await File.ReadAllTextAsync(eventsPath));
            var events = eventsDoc.RootElement.EnumerateArray().Select(e => new GeneratedEvent(
                e.GetProperty("eventId").GetString()!,
                e.GetProperty("machineId").GetString()!,
                DateTime.Parse(e.GetProperty("timestamp").GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal),
                e.GetProperty("severity").GetString()!,
                e.GetProperty("code").GetString()!,
                e.GetProperty("message").GetString()!)).ToList();

            using var truthDoc = JsonDocument.Parse(await File.ReadAllTextAsync(truthPath));
            DateTime? firstErrorAt = null;
            if (truthDoc.RootElement.TryGetProperty("firstError", out var firstError) &&
                firstError.ValueKind == JsonValueKind.Object &&
                firstError.TryGetProperty("timestamp", out var ts))
            {
                firstErrorAt = DateTime.Parse(ts.GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
            }

            return new GeneratedScenario(seed, events, firstErrorAt);
        }
        finally
        {
            tempDir.Delete(recursive: true);
        }
    }

    private static string ResolvePythonExecutable()
    {
        var configured = Environment.GetEnvironmentVariable("PYTHON");
        var candidates = string.IsNullOrWhiteSpace(configured)
            ? new[] { "python3", "python" }
            : new[] { configured, "python3", "python" };

        foreach (var candidate in candidates)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = candidate,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false
                };
                psi.ArgumentList.Add("--version");
                using var proc = Process.Start(psi);
                if (proc is null) continue;
                var output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(3000);
                if (proc.ExitCode == 0 && output.StartsWith("Python 3", StringComparison.Ordinal))
                    return candidate;
            }
            catch
            {
                // Try next executable name.
            }
        }

        throw new InvalidOperationException("Python 3 executable was not found on PATH.");
    }

    private static string FindRepoFile(params string[] segments)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(new[] { dir.FullName }.Concat(segments).ToArray());
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException($"Could not locate {Path.Combine(segments)}.");
    }

    private static async Task PostAllEventsAsync(HttpClient client, IReadOnlyList<GeneratedEvent> events)
    {
        foreach (var ev in events)
        {
            var resp = await PostSingleEventAsync(client, ev);
            Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        }
    }

    private static Task<HttpResponseMessage> PostSingleEventAsync(HttpClient client, GeneratedEvent ev)
    {
        return client.PostAsJsonAsync("/api/events", new
        {
            eventId = ev.EventId,
            machineId = ev.MachineId,
            timestamp = ev.Timestamp.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            severity = ev.Severity,
            code = ev.Code,
            message = ev.Message
        });
    }

    private static async Task PostRawAsync(HttpClient client, string machineId, string timestamp, string severity)
    {
        var resp = await client.PostAsJsonAsync("/api/events", new
        {
            eventId = Guid.NewGuid().ToString("D"),
            machineId,
            timestamp,
            severity,
            code = severity == "ERROR" ? "SENSOR_FAILURE" : "TEMP_HIGH",
            message = "Early warning QA event."
        });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
    }

    private static async Task<List<EarlyWarningReportDto>> WaitForReportsAsync(
        HttpClient client, string episodeId, int minCount)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        var reports = new List<EarlyWarningReportDto>();
        while (DateTime.UtcNow < deadline)
        {
            reports = await client.GetFromJsonAsync<List<EarlyWarningReportDto>>(
                $"/api/early-warnings/{episodeId}/reports", ApiTestFactory.JsonOptions) ?? new();
            if (reports.Count >= minCount &&
                reports.All(r => r.Status != "GENERATION_PENDING" && r.Status != "GENERATING"))
                return reports;
            await Task.Delay(100);
        }
        return reports;
    }

    private static async Task<AlertDto> WaitForAlertAsync(
        HttpClient client, string eventId, Func<AlertDto, bool> predicate)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var alerts = await client.GetFromJsonAsync<List<AlertDto>>(
                "/api/alerts", ApiTestFactory.JsonOptions) ?? new();
            var match = alerts.FirstOrDefault(a => a.EventId == eventId && predicate(a));
            if (match is not null)
                return match;
            await Task.Delay(100);
        }
        throw new TimeoutException($"Timed out waiting for alert {eventId}.");
    }
}