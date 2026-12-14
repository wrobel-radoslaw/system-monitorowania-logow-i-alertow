using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiIntegrationTests.Infrastructure;
using backend.Data;
using backend.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApiIntegrationTests.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class EarlyWarningTests : IAsyncLifetime
{
    private readonly ApiTestFactory _factory;
    private readonly HttpClient _client;

    public EarlyWarningTests(ApiTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    public Task InitializeAsync() => _factory.ResetStateAsync();

    public Task DisposeAsync()
    {
        _client.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task GradualDegradation_OpensBeforeFirstError_AndStoresVersionedAiReport()
    {
        using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(FindFixture()));
        var root = fixture.RootElement;
        var machineId = root.GetProperty("machineId").GetString()!;
        EarlyWarningDto? detected = null;

        foreach (var ev in root.GetProperty("events").EnumerateArray())
        {
            var response = await _client.PostAsJsonAsync("/api/events", new
            {
                eventId = ev.GetProperty("eventId").GetString(),
                machineId,
                timestamp = ev.GetProperty("timestamp").GetString(),
                severity = ev.GetProperty("severity").GetString(),
                code = ev.GetProperty("code").GetString(),
                message = ev.GetProperty("message").GetString()
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            if (ev.GetProperty("eventId").GetString() == "gd-013")
            {
                var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
                    "/api/early-warnings", ApiTestFactory.JsonOptions);
                detected = Assert.Single(episodes!);
            }
        }

        Assert.NotNull(detected);
        var groundTruth = root.GetProperty("groundTruth");
        var firstErrorAt = DateTime.Parse(groundTruth.GetProperty("firstErrorAt").GetString()!).ToUniversalTime();
        var expectedLeadSeconds = groundTruth.GetProperty("leadTimeSeconds").GetInt32();
        Assert.Equal(expectedLeadSeconds, (int)(firstErrorAt - detected.DetectedAt).TotalSeconds);
        Assert.Equal(1m, detected.BaselineWarnAverage);
        Assert.Equal(3m, detected.Threshold);
        Assert.Equal(4, detected.CurrentWarnCount);
        Assert.Contains("gd-005", detected.SourceEventIds);
        Assert.Contains("gd-012", detected.SourceEventIds);

        var reports = await WaitForReportsAsync(detected.EpisodeId);
        Assert.NotNull(reports);
        Assert.Equal(new[] { 1, 2 }, reports.Select(r => r.Version));
        Assert.All(reports, report => Assert.Equal("READY", report.Status));
        Assert.All(reports, report => Assert.NotNull(report.Summary));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var storedReports = await db.EarlyWarningReports.AsNoTracking()
            .Where(report => report.EpisodeId == detected.EpisodeId)
            .OrderBy(report => report.Version)
            .ToListAsync();
        using var firstEvidence = JsonDocument.Parse(storedReports[0].EvidenceJson);
        using var secondEvidence = JsonDocument.Parse(storedReports[1].EvidenceJson);
        Assert.Equal("2026-01-01T08:07:00Z", firstEvidence.RootElement.GetProperty("lastUpdatedAt").GetDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"));
        Assert.Equal("2026-01-01T08:09:00Z", secondEvidence.RootElement.GetProperty("lastUpdatedAt").GetDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"));
    }

    [Fact]
    public async Task SingleWarnSpike_DoesNotOpenEpisode()
    {
        var machine = $"single-spike-{Guid.NewGuid():N}";
        for (var minute = 0; minute < 5; minute++)
            await PostAsync(machine, $"2026-01-02T08:0{minute}:10Z", "WARN");
        for (var second = 5; second < 45; second += 10)
            await PostAsync(machine, $"2026-01-02T08:05:{second:00}Z", "WARN");
        await PostAsync(machine, "2026-01-02T08:06:10Z", "WARN");
        await PostAsync(machine, "2026-01-02T08:07:00Z", "INFO");

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        Assert.DoesNotContain(episodes!, e => e.MachineId == machine);
    }

    [Fact]
    public async Task PartialLatestWindow_IsNotUsedUntilWatermarkPassesItsEnd()
    {
        var machine = $"partial-window-{Guid.NewGuid():N}";
        for (var minute = 0; minute < 5; minute++)
            await PostAsync(machine, $"2026-01-05T08:0{minute}:10Z", "WARN");
        for (var second = 5; second < 45; second += 10)
            await PostAsync(machine, $"2026-01-05T08:05:{second:00}Z", "WARN");
        for (var second = 5; second < 45; second += 10)
            await PostAsync(machine, $"2026-01-05T08:06:{second:00}Z", "WARN");

        // Timestamp 08:06:59 closes the 08:05 window but does not close 08:06.
        await PostAsync(machine, "2026-01-05T08:06:59Z", "INFO");
        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        Assert.DoesNotContain(episodes!, e => e.MachineId == machine);

        // Advancing the event-time watermark to 08:07 closes both elevated windows.
        await PostAsync(machine, "2026-01-05T08:07:00Z", "INFO");
        episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        Assert.Single(episodes!, e => e.MachineId == machine && e.Status == "OPEN");
    }

    [Fact]
    public async Task InvalidAiSchema_MarksReportFailedWithoutSavingGeneratedFields()
    {
        _factory.AiStub.SetResponse("""
            {"summary":"Looks degraded.","hypotheses":[],"recommendedChecks":[],"dataLimitations":[],"eventIds":["model-invented"]}
            """);
        using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(FindFixture()));
        var machineId = fixture.RootElement.GetProperty("machineId").GetString()!;
        foreach (var ev in fixture.RootElement.GetProperty("events").EnumerateArray())
        {
            if (ev.GetProperty("eventId").GetString() == "gd-014") break;
            var response = await _client.PostAsJsonAsync("/api/events", new
            {
                eventId = ev.GetProperty("eventId").GetString(),
                machineId,
                timestamp = ev.GetProperty("timestamp").GetString(),
                severity = ev.GetProperty("severity").GetString(),
                code = ev.GetProperty("code").GetString(),
                message = ev.GetProperty("message").GetString()
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var episode = Assert.Single(episodes!, e => e.MachineId == machineId);
        var reports = await WaitForSingleReportAsync(episode.EpisodeId);
        var report = Assert.Single(reports);
        Assert.Equal("GENERATION_FAILED", report.Status);
        Assert.Null(report.Summary);
    }

    [Fact]
    public async Task InsufficientBaselineHistory_CreatesUnconfirmedAssessment()
    {
        var machine = $"short-history-{Guid.NewGuid():N}";
        for (var minute = 0; minute < 4; minute++)
            await PostAsync(machine, $"2026-01-03T08:0{minute}:10Z", "WARN");
        for (var minute = 4; minute < 6; minute++)
            for (var second = 5; second < 45; second += 10)
                await PostAsync(machine, $"2026-01-03T08:0{minute}:{second:00}Z", "WARN");
        await PostAsync(machine, "2026-01-03T08:06:00Z", "INFO");

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var assessment = Assert.Single(episodes!, e => e.MachineId == machine);
        Assert.Equal("INSUFFICIENT_DATA", assessment.Status);
        Assert.Null(assessment.BaselineWarnAverage);
        Assert.Null(assessment.Threshold);

        var reports = await WaitForSingleReportAsync(assessment.EpisodeId);
        var report = Assert.Single(reports);
        Assert.Equal("READY", report.Status);
        Assert.Contains(report.DataLimitations,
            limitation => limitation.Contains("Insufficient complete normal-operation history", StringComparison.Ordinal));
    }

    [Fact]
    public async Task MissingBaselineWindow_CreatesUnconfirmedReportWithDataLimitations()
    {
        var machine = $"baseline-gap-{Guid.NewGuid():N}";
        await PostAsync(machine, "2026-01-04T08:01:10Z", "WARN");
        await PostAsync(machine, "2026-01-04T08:03:10Z", "WARN");
        await PostAsync(machine, "2026-01-04T08:04:10Z", "WARN");
        for (var minute = 5; minute < 7; minute++)
            for (var second = 5; second < 45; second += 10)
                await PostAsync(machine, $"2026-01-04T08:0{minute}:{second:00}Z", "WARN");
        await PostAsync(machine, "2026-01-04T08:07:00Z", "INFO");

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var assessment = Assert.Single(episodes!, e => e.MachineId == machine);
        Assert.Equal("INSUFFICIENT_DATA", assessment.Status);
        Assert.Null(assessment.BaselineWarnAverage);
        Assert.Null(assessment.Threshold);
        Assert.Contains("not confirmed", assessment.WarningReason, StringComparison.OrdinalIgnoreCase);

        var reports = await WaitForSingleReportAsync(assessment.EpisodeId);
        var report = Assert.Single(reports);
        Assert.Equal("READY", report.Status);
        Assert.Contains("Insufficient data to confirm degradation", report.Summary);
        Assert.Contains(report.DataLimitations,
            limitation => limitation.Contains("Insufficient complete normal-operation history", StringComparison.Ordinal));
        Assert.All(report.Hypotheses,
            hypothesis => Assert.StartsWith("Unconfirmed hypothesis:", hypothesis, StringComparison.Ordinal));
    }

    [Fact]
    public async Task LaterCompleteHistory_PromotesTheExistingAssessment()
    {
        var machine = $"assessment-promotion-{Guid.NewGuid():N}";
        for (var minute = 0; minute < 4; minute++)
            await PostAsync(machine, $"2026-01-06T08:0{minute}:10Z", "WARN");
        for (var minute = 4; minute < 6; minute++)
            for (var second = 5; second < 55; second += 10)
                await PostAsync(machine, $"2026-01-06T08:0{minute}:{second:00}Z", "WARN");
        await PostAsync(machine, "2026-01-06T08:06:00Z", "INFO");

        var assessmentEpisodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var assessment = Assert.Single(assessmentEpisodes!, e => e.MachineId == machine);
        Assert.Equal("INSUFFICIENT_DATA", assessment.Status);

        for (var second = 5; second < 55; second += 10)
            await PostAsync(machine, $"2026-01-06T08:06:{second:00}Z", "WARN");
        for (var second = 5; second < 55; second += 10)
            await PostAsync(machine, $"2026-01-06T08:07:{second:00}Z", "WARN");
        await PostAsync(machine, "2026-01-06T08:08:00Z", "INFO");

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var promoted = Assert.Single(episodes!, e => e.MachineId == machine);
        Assert.Equal(assessment.EpisodeId, promoted.EpisodeId);
        Assert.Equal("OPEN", promoted.Status);
        Assert.Equal(1.8m, promoted.BaselineWarnAverage);
        Assert.Equal(3.8m, promoted.Threshold);
        Assert.Equal("2026-01-06T08:07:00Z", promoted.DetectedAt.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"));

        var reports = await WaitForReportsAsync(promoted.EpisodeId);
        Assert.Contains(reports, report => report.Version >= 2);
    }

    [Fact]
    public async Task AiOutage_DoesNotBlockCriticalEventAlertOrWebhook()
    {
        _factory.AiStub.SetStatusCode(HttpStatusCode.ServiceUnavailable);
        var machine = $"ai-outage-{Guid.NewGuid():N}";
        for (var minute = 0; minute < 5; minute++)
            await PostAsync(machine, $"2026-01-07T08:0{minute}:10Z", "WARN");
        for (var minute = 5; minute < 7; minute++)
            for (var second = 5; second < 55; second += 10)
                await PostAsync(machine, $"2026-01-07T08:0{minute}:{second:00}Z", "WARN");
        await PostAsync(machine, "2026-01-07T08:07:00Z", "INFO");

        var criticalId = $"critical-during-ai-outage-{Guid.NewGuid():N}";
        var criticalResponse = await _client.PostAsJsonAsync("/api/events", new
        {
            eventId = criticalId,
            machineId = machine,
            timestamp = "2026-01-07T08:07:10Z",
            severity = "CRITICAL",
            code = "AI_OUTAGE_CRITICAL",
            message = "Critical event while AI provider is unavailable."
        });
        Assert.Equal(HttpStatusCode.Created, criticalResponse.StatusCode);

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var episode = Assert.Single(episodes!, e => e.MachineId == machine && e.Status == "OPEN");
        var reports = await WaitForSingleReportAsync(episode.EpisodeId);
        Assert.Equal("GENERATION_FAILED", Assert.Single(reports).Status);

        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline && !_factory.WebhookRecorder.Calls.Any(c => c.Payload?.EventId == criticalId))
            await Task.Delay(100);
        Assert.Contains(_factory.WebhookRecorder.Calls, c => c.Payload?.EventId == criticalId);
    }

    [Fact]
    public async Task ReportVersions_RemainAvailableToANewApiHost()
    {
        var machine = $"restart-report-{Guid.NewGuid():N}";
        for (var minute = 0; minute < 5; minute++)
            await PostAsync(machine, $"2026-01-08T08:0{minute}:10Z", "WARN");
        for (var minute = 5; minute < 8; minute++)
            for (var second = 5; second < 55; second += 10)
                await PostAsync(machine, $"2026-01-08T08:0{minute}:{second:00}Z", "WARN");
        await PostAsync(machine, "2026-01-08T08:08:00Z", "INFO");

        var episodes = await _client.GetFromJsonAsync<List<EarlyWarningDto>>(
            "/api/early-warnings", ApiTestFactory.JsonOptions);
        var episode = Assert.Single(episodes!, e => e.MachineId == machine && e.Status == "OPEN");
        var beforeRestart = await WaitForReportsAsync(episode.EpisodeId);
        Assert.True(beforeRestart.Count >= 2);

        await using var restartedFactory = ApiTestFactory.ForConnectionString(_factory.ConnectionString);
        await restartedFactory.InitializeAsync();
        using var restartedClient = restartedFactory.CreateClient();
        var afterRestart = await restartedClient.GetFromJsonAsync<List<EarlyWarningReportDto>>(
            $"/api/early-warnings/{episode.EpisodeId}/reports", ApiTestFactory.JsonOptions);
        Assert.NotNull(afterRestart);
        Assert.Equal(beforeRestart.Select(r => r.Version), afterRestart!.Select(r => r.Version));
        Assert.All(afterRestart!, report => Assert.Equal("READY", report.Status));
    }

    private async Task PostAsync(string machineId, string timestamp, string severity)
    {
        var response = await _client.PostAsJsonAsync("/api/events", new
        {
            eventId = Guid.NewGuid().ToString("D"),
            machineId,
            timestamp,
            severity,
            code = "TEST_EVENT",
            message = "Early warning detector fixture event."
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<List<EarlyWarningReportDto>> WaitForReportsAsync(string episodeId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        List<EarlyWarningReportDto> reports = new();
        while (DateTime.UtcNow < deadline)
        {
            reports = await _client.GetFromJsonAsync<List<EarlyWarningReportDto>>(
                $"/api/early-warnings/{episodeId}/reports", ApiTestFactory.JsonOptions) ?? new();
            if (reports.Count >= 2 && reports.All(r => r.Status == "READY" || r.Status == "GENERATION_FAILED"))
                return reports;
            await Task.Delay(100);
        }
        return reports;
    }

    private async Task<List<EarlyWarningReportDto>> WaitForSingleReportAsync(string episodeId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        List<EarlyWarningReportDto> reports = new();
        while (DateTime.UtcNow < deadline)
        {
            reports = await _client.GetFromJsonAsync<List<EarlyWarningReportDto>>(
                $"/api/early-warnings/{episodeId}/reports", ApiTestFactory.JsonOptions) ?? new();
            if (reports.Count == 1 && reports[0].Status != "GENERATION_PENDING" && reports[0].Status != "GENERATING")
                return reports;
            await Task.Delay(100);
        }
        return reports;
    }

    private static string FindFixture()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "fixtures", "gradual-degradation.json");
            if (File.Exists(candidate)) return candidate;
            directory = directory.Parent;
        }
        throw new FileNotFoundException("Could not locate fixtures/gradual-degradation.json.");
    }
}
