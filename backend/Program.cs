using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.RegularExpressions;
using Npgsql;
using backend.Data;
using backend.Models;
using backend.DTOs;
using backend.Enums;
using backend.Services;
using backend.Options;

var allowedSeverities = new[]
{
    "INFO", "WARN", "ERROR", "CRITICAL"
};

var allowedStatuses = new[]
{
    "NEW", "ACKNOWLEDGED", "RESOLVED"
};

var builder = WebApplication.CreateBuilder(args);

// Konfiguracja JSON
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter(
            allowIntegerValues: false
        )
    );
});

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        // Minimal API can produce its own ProblemDetails before the endpoint
        // runs (for example, when JSON binding fails). Keep those responses
        // aligned with errors created by ApiProblem below.
        var statusCode = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
        context.ProblemDetails.Extensions["code"] = statusCode switch
        {
            StatusCodes.Status400BadRequest => "BAD_REQUEST",
            StatusCodes.Status404NotFound => "NOT_FOUND",
            StatusCodes.Status409Conflict => "CONFLICT",
            StatusCodes.Status503ServiceUnavailable => "SERVICE_UNAVAILABLE",
            _ => "HTTP_ERROR"
        };
    };
});

builder.Services.AddOptions<EarlyWarningOptions>()
    .Bind(builder.Configuration.GetSection("EarlyWarning"))
    .Validate(o => o.WindowSeconds > 0 && o.BaselineWindowCount > 0 &&
        o.RequiredConsecutiveWindows > 0 && o.ThresholdAdditive >= 0 && o.ThresholdMultiplier > 0,
        "Nieprawidłowa konfiguracja EarlyWarning.")
    .ValidateOnStart();
builder.Services.AddScoped<EarlyWarningDetectionService>();
builder.Services.AddOptions<AiOptions>().Bind(builder.Configuration.GetSection("Ai"));
builder.Services.AddHttpClient<AiReportsService>();
builder.Services.AddOptions<OllamaOptions>()
    .Bind(builder.Configuration.GetSection("Ollama"))
    .Validate(o => Uri.TryCreate(o.Url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps),
        "Ollama:Url musi być poprawnym adresem HTTP lub HTTPS.")
    .Validate(o => !string.IsNullOrWhiteSpace(o.Model), "Ollama:Model nie może być pusty.")
    .ValidateOnStart();
builder.Services.AddHttpClient<OllamaChatService>((services, client) =>
{
    var ollama = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<OllamaOptions>>().Value;
    client.BaseAddress = new Uri(ollama.Url.TrimEnd('/') + "/", UriKind.Absolute);
    client.Timeout = Timeout.InfiniteTimeSpan;
});
builder.Services.AddSingleton<EarlyWarningReportQueue>();
builder.Services.AddScoped<EarlyWarningReportService>();

// Konfiguracja bazy danych
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

if (string.IsNullOrEmpty(connectionString))
{
    throw new InvalidOperationException(
        "Brak konfiguracji ConnectionStrings:DefaultConnection"
    );
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// Konfiguracja webhooka
var webhookUrl = builder.Configuration["Webhook:Url"];

if (string.IsNullOrWhiteSpace(webhookUrl))
{
    throw new InvalidOperationException(
        "Brak konfiguracji Webhook:Url");
}

builder.Services.AddHttpClient("Webhook", client =>
{
    client.BaseAddress = new Uri(webhookUrl);
    client.Timeout = TimeSpan.FromSeconds(10);
});

// Dispatcher alertów
builder.Services.AddHostedService<AlertDispatcherService>();
builder.Services.AddHostedService<AiReportWorker>();

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.MapPost("/api/chat", async (
    ChatRequest request,
    OllamaChatService chat,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    if (request.Messages is null || request.Messages.Count is < 1 or > 30 ||
        request.Messages.Any(message => message is null ||
            (message.Role != "user" && message.Role != "assistant") ||
            string.IsNullOrWhiteSpace(message.Content) || message.Content.Length > 4000) ||
        request.Messages[^1].Role != "user")
    {
        return ApiProblem(StatusCodes.Status400BadRequest, "Bad Request",
            "Wymagana jest historia 1–30 wiadomości user/assistant, każda o długości do 4000 znaków, zakończona wiadomością user.");
    }

    try
    {
        var reply = await chat.ReplyAsync(request.Messages, cancellationToken);
        return Results.Ok(new ChatReply(reply));
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
        throw;
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException or System.Text.Json.JsonException)
    {
        logger.LogWarning(ex, "Ollama chat request failed.");
        return ApiProblem(StatusCodes.Status503ServiceUnavailable, "Service Unavailable",
            "Asystent AI jest niedostępny.");
    }
})
    .WithTags("AI")
    .WithSummary("Odpowiada na pytanie na podstawie historii rozmowy i danych systemu")
    .Produces<ChatReply>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

// =====================================================
// AUTOMATYCZNE MIGRACJE BAZY DANYCH
// =====================================================

// =====================================================
// AUTOMATYCZNE MIGRACJE BAZY DANYCH
// =====================================================

if (!app.Environment.IsEnvironment("Testing"))
{
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        try
        {
            app.Logger.LogInformation(
                "Applying database migrations..."
            );

            await db.Database.MigrateAsync();

            app.Logger.LogInformation(
                "Database migrations applied successfully."
            );
        }
        catch (Exception ex)
        {
            app.Logger.LogCritical(
                ex,
                "Failed to apply database migrations."
            );

            throw;
        }
    }
}
else
{
    app.Logger.LogInformation(
        "Skipping automatic database migrations in Testing environment."
    );
}

// Middleware obsługujący niedostępność bazy danych
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex) when (IsDatabaseUnavailable(ex))
    {
        app.Logger.LogError(
            ex,
            "Database operation failed."
        );

        if (!context.Response.HasStarted)
        {
            context.Response.Clear();
            context.Response.StatusCode =
                StatusCodes.Status503ServiceUnavailable;

            await ApiProblem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Service Unavailable",
                detail: "Baza danych jest niedostępna."
            ).ExecuteAsync(context);
        }
    }
});

// Minimal API body-binding failures can return an empty 400 response before
// the endpoint runs. Normalize those chat errors to the documented contract.
app.Use(async (context, next) =>
{
    await next();

    if (context.Request.Path == "/api/chat" &&
        context.Response.StatusCode == StatusCodes.Status400BadRequest &&
        !context.Response.HasStarted &&
        context.Response.ContentLength is null or 0)
    {
        context.Response.Clear();
        await ApiProblem(StatusCodes.Status400BadRequest, "Bad Request",
            "Nieprawidłowy lub pusty JSON żądania.").ExecuteAsync(context);
    }
});

// Swagger
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}


// =====================================================
// HEALTH CHECK
// =====================================================

app.MapGet("/api/health", async (
    AppDbContext db,
    CancellationToken cancellationToken) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync(cancellationToken);

        if (!canConnect)
        {
            return Results.Json(new
                {
                    status = "unhealthy",
                    database = "disconnected"
                }, statusCode: 503);
        }

        await db.Database.ExecuteSqlRawAsync(
            "SELECT 1",
            cancellationToken
        );

        return Results.Ok(new
        {
            status = "healthy",
            database = "connected"
        });

    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Database connection failed.");

        return Results.Json(new
        {
            status = "unhealthy",
            database = "disconnected"
        }, statusCode: 503);
    }
})
    .WithTags("Health")
    .WithSummary("Sprawdza dostępność API i bazy danych");


// =====================================================
// POST /api/events
// =====================================================

app.MapPost("/api/events", async (
    CreateEventRequest request,
    AppDbContext db,
    EarlyWarningDetectionService earlyWarningDetector,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    // Walidacja wymaganych pól
    if (string.IsNullOrWhiteSpace(request.MachineId) ||
        string.IsNullOrWhiteSpace(request.Timestamp) ||
        string.IsNullOrWhiteSpace(request.Severity) ||
        string.IsNullOrWhiteSpace(request.Code) ||
        string.IsNullOrWhiteSpace(request.Message))
    {
        return ApiProblem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Bad Request",
            detail: "Wszystkie wymagane pola muszą być uzupełnione."
        );
    }

    // Walidacja eventId
    if (request.EventId != null &&
        string.IsNullOrWhiteSpace(request.EventId))
    {
        return ApiProblem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Bad Request",
            detail: "eventId nie może być pusty."
        );
    }

    // Walidacja severity
    if (!allowedSeverities.Contains(request.Severity))
    {
        return ApiProblem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Bad Request",
            detail: "Nieprawidłowe severity. Dozwolone wartości: INFO, WARN, ERROR, CRITICAL."
        );
    }

    // Walidacja ISO 8601 ze strefą czasową
    bool hasTimezone = Regex.IsMatch(
        request.Timestamp,
        @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:\d{2})$"
    );

    bool validTimestamp = DateTimeOffset.TryParse(
        request.Timestamp,
        CultureInfo.InvariantCulture,
        DateTimeStyles.None,
        out var parsedTimestamp
    );

    if (!hasTimezone || !validTimestamp)
    {
        return ApiProblem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Bad Request",
            detail: "Nieprawidłowy format timestamp. Oczekiwany ISO 8601 ze strefą czasową."
        );
    }

    // Konwersja do UTC
    DateTime timestamp = parsedTimestamp.UtcDateTime;

    // Generowanie eventId, jeśli nie został podany
    string eventId = request.EventId ?? Guid.NewGuid().ToString("D");

    var newEvent = new Event
    {
        EventId = eventId,
        MachineId = request.MachineId,
        Timestamp = timestamp,
        Severity = request.Severity,
        Code = request.Code,
        Message = request.Message,
        Status = "NEW"
    };

    db.Events.Add(newEvent);

    Alert? newAlert = null;

    // Reguła ERROR_CRITICAL
    if (newEvent.Severity == "ERROR" ||
        newEvent.Severity == "CRITICAL")
    {
        newAlert = new Alert
        {
            AlertId = Guid.NewGuid().ToString(),
            EventId = newEvent.EventId,
            MachineId = newEvent.MachineId,
            RuleName = "ERROR_CRITICAL",
            Severity = newEvent.Severity,
            TriggeredAt = DateTime.UtcNow,
            DeliveryStatus = "PENDING",
            Attempts = 0
        };

        db.Alerts.Add(newAlert);
    }

    // Zapis zdarzenia i alertu
    try
    {
        await db.SaveChangesAsync(cancellationToken);
    }
    catch (DbUpdateException ex) when (
        ex.InnerException is PostgresException postgresException &&
        postgresException.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return ApiProblem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Conflict",
            detail: $"Zdarzenie o eventId '{eventId}' już istnieje."
        );
    }

    // Best-effort: detector errors must not block event storage or critical alerts.
    try
    {
        await earlyWarningDetector.ProcessEventAsync(newEvent, cancellationToken);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Early warning processing failed for event {EventId}", eventId);
    }

    var response = ToEventDTO(newEvent);

    return Results.Created(
        $"/api/events/{eventId}",
        response
    );
})
    .WithTags("Events")
    .WithSummary("Tworzy nowe zdarzenie")
    .WithDescription("Tworzy zdarzenie. Identyfikator jest generowany automatycznie, jeśli nie został podany. Status nowego zdarzenia zawsze wynosi NEW.")
    .Produces<EventDto>(StatusCodes.Status201Created)
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status409Conflict)
    .ProducesProblem(StatusCodes.Status503ServiceUnavailable);


// =====================================================
// GET /api/events
// =====================================================

app.MapGet("/api/events", async (
    AppDbContext db,
    string? machineId,
    string? severity,
    string? status,
    DateTimeOffset? from,
    DateTimeOffset? to,
    int page = 1,
    int pageSize = 50,
    CancellationToken cancellationToken = default) =>
{
    // Walidacja paginacji
    if (page < 1)
    {
        return ApiProblem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Bad Request",
            detail: "Numer strony musi być większy od 0."
        );
    }

    if (pageSize < 1 || pageSize > 100)
    {
        return ApiProblem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Bad Request",
            detail: "pageSize musi mieścić się w zakresie od 1 do 100."
        );
    }

    long skip = ((long)page - 1) * pageSize;

    if (skip > int.MaxValue)
    {
        return ApiProblem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Bad Request",
            detail: "Numer strony jest zbyt duży."
        );
    }
    // Walidacja severity
    if (severity != null && !allowedSeverities.Contains(severity))
    {
        return ApiProblem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Bad Request",
            detail: "Nieprawidłowy severity."
        );
    }

    // Walidacja status
    if (status != null && !allowedStatuses.Contains(status))
    {
        return ApiProblem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Bad Request",
            detail: "Nieprawidłowy status."
        );
    }

    // Walidacja zakresu dat
    if (from.HasValue && to.HasValue && from.Value >= to.Value)
    {
        return ApiProblem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Bad Request",
            detail: "Data początkowa musi być wcześniejsza od końcowej."
        );
    }

    // Pobranie zdarzeń
    var query = db.Events
        .AsNoTracking()
        .AsQueryable();

    // Filtrowanie
    if (!string.IsNullOrWhiteSpace(machineId))
    {
        query = query.Where(e => e.MachineId == machineId);
    }

    if (severity != null)
    {
        query = query.Where(e => e.Severity == severity);
    }

    if (status != null)
    {
        query = query.Where(e => e.Status == status);
    }

    if (from.HasValue)
    {
        query = query.Where(
            e => e.Timestamp >= from.Value.UtcDateTime
        );
    }

    if (to.HasValue)
    {
        query = query.Where(
            e => e.Timestamp < to.Value.UtcDateTime
        );
    }

    // Liczba wyników po filtrowaniu
    var totalCount = await query.CountAsync(cancellationToken);

    // Sortowanie i paginacja
    var events = await query
        .OrderByDescending(e => e.Timestamp)
        .ThenBy(e => e.EventId)
        .Skip((int)skip)
        .Take(pageSize)
        .ToListAsync(cancellationToken);

    // Mapowanie na DTO
    var items = events
        .Select(ToEventDTO)
        .ToList();

    var response = new PaginatedEventsDto
    {
        Items = items,
        Page = page,
        PageSize = pageSize,
        TotalCount = totalCount,
        TotalPages = (int)Math.Ceiling(
            (double)totalCount / pageSize
        )
    };

    return Results.Ok(response);
})
    .WithTags("Events")
    .WithSummary("Pobiera listę zdarzeń")
    .Produces<PaginatedEventsDto>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
// =====================================================
// GET /api/events/{eventId}
// =====================================================

app.MapGet("/api/events/{eventId}", async (
    string eventId,
    AppDbContext db,
    CancellationToken cancellationToken) =>
{
    var foundEvent = await db.Events
        .AsNoTracking()
        .FirstOrDefaultAsync(
            e => e.EventId == eventId,
            cancellationToken
        );

    if (foundEvent == null)
    {
        return ApiProblem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Not Found",
            detail: $"Nie znaleziono zdarzenia o eventId '{eventId}'."
        );
    }

    return Results.Ok(ToEventDTO(foundEvent));
})
    .WithTags("Events")
    .WithSummary("Pobiera pojedyncze zdarzenie")
    .Produces<EventDto>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status503ServiceUnavailable);


// =====================================================
// PATCH /api/events/{eventId}/status
// =====================================================

app.MapPatch("/api/events/{eventId}/status", async (
    string eventId,
    StatusChangeRequest request,
    AppDbContext db,
    CancellationToken cancellationToken) =>
{
// Walidacja pól
    if (request.ExpectedStatus == null ||
        request.Status == null)
    {
    return ApiProblem(
        statusCode: StatusCodes.Status400BadRequest,
        title: "Bad Request",
        detail: "expectedStatus i status są wymagane."
    );
}


// Walidacja wartości enum
if (!Enum.IsDefined(request.ExpectedStatus.Value))
{
    return ApiProblem(
        statusCode: StatusCodes.Status400BadRequest,
        title: "Bad Request",
        detail: "Nieprawidłowy expectedStatus."
    );
}

if (!Enum.IsDefined(request.Status.Value))
{
    return ApiProblem(
        statusCode: StatusCodes.Status400BadRequest,
        title: "Bad Request",
        detail: "Nieprawidłowy status."
    );
}

// Walidacja dozwolonych przejść
bool isAllowedTransition =
    (request.ExpectedStatus.Value.ToString(),
     request.Status.Value.ToString()) switch
    {
        ("NEW", "ACKNOWLEDGED") => true,
        ("NEW", "RESOLVED") => true,
        ("ACKNOWLEDGED", "RESOLVED") => true,
        _ => false
    };

if (!isAllowedTransition)
{
    return ApiProblem(
        statusCode: StatusCodes.Status409Conflict,
        title: "Conflict",
        detail: "Niedozwolone przejście między statusami."
    );
}

// Konwersja enumów na string
string expectedStatus = request.ExpectedStatus.Value.ToString();
string targetStatus = request.Status.Value.ToString();

    // Atomowa aktualizacja tylko wtedy, gdy status jest zgodny
    var updated = await db.Events
        .Where(e =>
            e.EventId == eventId &&
            e.Status == expectedStatus)
        .ExecuteUpdateAsync(
            setters => setters.SetProperty(
                e => e.Status,
                targetStatus
            ),
            cancellationToken
        );

    if (updated == 0)
    {
        var exists = await db.Events
            .AnyAsync(
                e => e.EventId == eventId,
                cancellationToken
            );

        if (!exists)
        {
            return ApiProblem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Not Found",
                detail: "Nie znaleziono zdarzenia."
            );
        }

        return ApiProblem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Conflict",
            detail: "Status zdarzenia został wcześniej zmieniony."
        );
    }

    // Pobranie zaktualizowanego zdarzenia
    var foundEvent = await db.Events
        .AsNoTracking()
        .FirstAsync(
            e => e.EventId == eventId,
            cancellationToken
        );

    return Results.Ok(ToEventDTO(foundEvent));
})
    .WithTags("Events")
    .WithSummary("Zmienia status zdarzenia")
    .Produces<EventDto>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status409Conflict)
    .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

// =====================================================
// GET /api/alerts
// =====================================================

app.MapGet("/api/alerts", async (
    AppDbContext db,
    CancellationToken cancellationToken) =>
{
    var alerts = await db.Alerts
        .AsNoTracking()
        .OrderByDescending(a => a.TriggeredAt)
        .ThenBy(a => a.AlertId)
        .ToListAsync(cancellationToken);

    var response = alerts
        .Select(ToAlertDTO)
        .ToList();

    return Results.Ok(response);
})
    .WithTags("Alerts")
    .WithSummary("Pobiera listę wygenerowanych alertów")
    .Produces<List<AlertDto>>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

// =====================================================
// MAPOWANIE DTO
// =====================================================

app.MapGet("/api/early-warnings", async (AppDbContext db, CancellationToken cancellationToken) =>
{
    var episodes = await db.EarlyWarningEpisodes.AsNoTracking()
        .OrderByDescending(e => e.StartedAt)
        .ToListAsync(cancellationToken);
    return Results.Ok(episodes.Select(ToEarlyWarningDto).ToList());
})
    .WithTags("Early warnings")
    .WithSummary("Pobiera wykryte epizody wczesnego ostrzegania")
    .Produces<List<EarlyWarningDto>>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

app.MapGet("/api/early-warnings/{episodeId}", async (string episodeId, AppDbContext db, CancellationToken cancellationToken) =>
{
    var episode = await db.EarlyWarningEpisodes.AsNoTracking()
        .FirstOrDefaultAsync(e => e.EpisodeId == episodeId, cancellationToken);
    return episode is null ? ApiProblem(StatusCodes.Status404NotFound, "Not Found", $"Nie znaleziono epizodu '{episodeId}'.") : Results.Ok(ToEarlyWarningDto(episode));
})
    .WithTags("Early warnings")
    .WithSummary("Pobiera szczegóły epizodu")
    .Produces<EarlyWarningDto>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

app.MapGet("/api/early-warnings/{episodeId}/reports", async (string episodeId, AppDbContext db, CancellationToken cancellationToken) =>
{
    if (!await db.EarlyWarningEpisodes.AnyAsync(e => e.EpisodeId == episodeId, cancellationToken))
        return ApiProblem(StatusCodes.Status404NotFound, "Not Found", $"Nie znaleziono epizodu '{episodeId}'.");
    var reports = await db.EarlyWarningReports.AsNoTracking()
        .Where(r => r.EpisodeId == episodeId)
        .OrderBy(r => r.Version)
        .ToListAsync(cancellationToken);
    return Results.Ok(reports.Select(EarlyWarningReportService.ToDto).ToList());
})
    .WithTags("Early warnings")
    .WithSummary("Pobiera historię wersji raportów epizodu")
    .Produces<List<EarlyWarningReportDto>>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

app.MapGet("/api/early-warnings/{episodeId}/reports/{version:int}", async (string episodeId, int version, AppDbContext db, CancellationToken cancellationToken) =>
{
    var report = await db.EarlyWarningReports.AsNoTracking()
        .FirstOrDefaultAsync(r => r.EpisodeId == episodeId && r.Version == version, cancellationToken);
    return report is null ? ApiProblem(StatusCodes.Status404NotFound, "Not Found", $"Nie znaleziono raportu wersji {version} dla epizodu '{episodeId}'.") : Results.Ok(EarlyWarningReportService.ToDto(report));
})
    .WithTags("Early warnings")
    .WithSummary("Pobiera wskazaną wersję raportu epizodu")
    .Produces<EarlyWarningReportDto>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

static IResult ApiProblem(int statusCode, string title, string detail) => Results.Problem(
    statusCode: statusCode, title: title, detail: detail,
    extensions: new Dictionary<string, object?> { ["code"] = statusCode switch
    {
        StatusCodes.Status400BadRequest => "BAD_REQUEST",
        StatusCodes.Status404NotFound => "NOT_FOUND",
        StatusCodes.Status409Conflict => "CONFLICT",
        StatusCodes.Status503ServiceUnavailable => "SERVICE_UNAVAILABLE",
        _ => "HTTP_ERROR"
    } });

static EventDto ToEventDTO(Event e)
{
    return new EventDto
    {
        EventId = e.EventId,
        MachineId = e.MachineId,
        Timestamp = new DateTimeOffset(
            DateTime.SpecifyKind(e.Timestamp, DateTimeKind.Utc)
        ).ToString("O", CultureInfo.InvariantCulture),
        Severity = e.Severity,
        Code = e.Code,
        Message = e.Message,
        Status = e.Status
    };
}

static EarlyWarningDto ToEarlyWarningDto(EarlyWarningEpisode e)
{
    var windows = System.Text.Json.JsonSerializer.Deserialize<List<EarlyWarningWindowDto>>(
        e.WindowMetricsJson,
        new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? new();
    return new EarlyWarningDto(
        e.EpisodeId, e.MachineId, e.Status, e.StartedAt, e.DetectedAt, e.LastUpdatedAt, e.EndedAt,
        e.BaselineWarnAverage, e.Threshold, e.CurrentWarnCount, e.WindowSeconds,
        e.BaselineWindowCount, e.RequiredConsecutiveWindows, e.RuleVersion,
        e.WarningReason, e.SourceEventIds, windows);
}

static AlertDto ToAlertDTO(Alert a)
{
    return new AlertDto
    {
        AlertId = a.AlertId,
        EventId = a.EventId,
        MachineId = a.MachineId,
        RuleName = a.RuleName,
        Severity = a.Severity,
        TriggeredAt = new DateTimeOffset(
            DateTime.SpecifyKind(
                a.TriggeredAt,
                DateTimeKind.Utc
            )
        ),
        DeliveryStatus = a.DeliveryStatus switch
        {
            "PROCESSING" => AlertDeliveryStatus.PENDING,
            "PENDING" => AlertDeliveryStatus.PENDING,
            "SENT" => AlertDeliveryStatus.SENT,
            "FAILED" => AlertDeliveryStatus.FAILED,
            _ => throw new InvalidOperationException(
                $"Nieznany status dostarczenia alertu: {a.DeliveryStatus}"
            )
        },
        Attempts = a.Attempts,
        LastHttpStatus = a.LastHttpStatus,
        NextAttemptAt = a.NextAttemptAt,
        ClaimedUntil = a.ClaimedUntil
    };
}

// =====================================================
// OBSŁUGA BŁĘDÓW BAZY DANYCH
// =====================================================

static bool IsDatabaseUnavailable(Exception exception)
{
    while (exception != null)
    {
        if (exception is PostgresException postgresException)
        {
            // Błędy SQL związane ze schematem lub zapytaniem
            // nie oznaczają niedostępności bazy danych.
            return false;
        }

        if (exception is NpgsqlException ||
            exception is TimeoutException)
        {
            return true;
        }

        exception = exception.InnerException!;
    }

    return false;
}

app.Run();

public partial class Program { }
