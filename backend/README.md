# Backend – Log and Alert Monitoring System

Minimal REST API built with **ASP.NET Core Web API (.NET 10)**. The project uses **Entity Framework Core** and **Npgsql** to communicate with a PostgreSQL database.

## 1. Prerequisites

Before running the project, install:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- Git (when cloning from the repository)

Running the PostgreSQL service from the project's Docker Compose configuration (M1-DEV) is also required.

## 2. Starting the Database

Navigate to the repository root directory containing `compose.yaml` or `docker-compose.yml`.

Start the PostgreSQL service:

```powershell
docker compose up -d db
```

Check the container status:

```powershell
docker compose ps
```

The database container should report the `healthy` status.

Check the host port exposed by Docker:

```powershell
docker compose port db 5432
```

Example output:

```text
127.0.0.1:5433
```

## 3. Database Connection Configuration

The backend reads its connection string from the environment variable:

`ConnectionStrings__DefaultConnection`

Do not hardcode the database password in source code or commit it to the repository.

In PowerShell, set the environment variable:

```powershell
$dbPassword = Read-Host "Enter PostgreSQL password"

$connectionString = "Host=127.0.0.1;Port=5433;Database=csp;Username=csp;Pass" +
    "word=$dbPassword"

$env:ConnectionStrings__DefaultConnection = $connectionString
```

Replace:

- `5433` – with the port returned by `docker compose port db 5432`,
- `csp` – with the database name and user matching your PostgreSQL configuration,
- password – with your PostgreSQL user password.

**Important:** an environment variable set this way applies only to the current PowerShell session. Run the backend in the same terminal window.

## 4. Creating and Applying Database Migrations

The project uses Entity Framework Core to manage the database schema.

Before creating a migration, make sure that:

- the PostgreSQL container is running,
- `ConnectionStrings__DefaultConnection` is set,
- commands are executed inside the `backend` directory.

### Installing the EF Core CLI Tool

If `dotnet-ef` is not installed yet, run:

```powershell
dotnet tool install --global dotnet-ef
```

If it is already installed, verify its version:

```powershell
dotnet ef --version
```

The `Microsoft.EntityFrameworkCore.Design` package must also be available in the project. If it has not been added yet:

```powershell
dotnet add package Microsoft.EntityFrameworkCore.Design
```

### Creating a Migration

Navigate to the `backend` directory:

```powershell
cd backend
```

Create a new migration, for example for the `Event` entity:

```powershell
dotnet ef migrations add CreateEvents
```

A migration describes schema changes derived from entity configurations and `AppDbContext`.

Migration files are saved in the `Migrations` directory.

### Applying Migrations

To create or update tables in PostgreSQL, run:

```powershell
dotnet ef database update
```

Once completed successfully, the `events` table is available in the database.

### Useful Commands

List existing migrations:

```powershell
dotnet ef migrations list
```

Create another migration after modifying an entity:

```powershell
dotnet ef migrations add MigrationName
```

Apply all pending migrations:

```powershell
dotnet ef database update
```

**Important:** do not recreate migrations every time you start the application. Create a new migration only after changing the data model or entity configuration. For normal startup, applying existing migrations with `dotnet ef database update` is sufficient.

## 5. Running the Backend

Open the `backend` directory (if you are not already in it):

```powershell
cd backend
```

Restore dependencies:

```powershell
dotnet restore
```

Build the project:

```powershell
dotnet build
```

Run the application:

```powershell
dotnet run
```

With the current `launchSettings.json` configuration, the API is available at:

```text
http://localhost:5136
```

**Note:** run the backend in the same PowerShell session where you set the connection string environment variable.

## 6. Verifying the API

### Health Endpoint

Open:

[http://localhost:5136/api/health](http://localhost:5136/api/health)

This endpoint verifies connectivity to PostgreSQL.

Example response when connected:

**HTTP 200 OK**

```json
{
  "status": "healthy",
  "database": "connected"
}
```

When the database cannot be reached:

**HTTP 503 Service Unavailable**

```json
{
  "status": "unhealthy",
  "database": "disconnected"
}
```

### Swagger Documentation

After starting the backend, open in a browser:

[http://localhost:5136/swagger](http://localhost:5136/swagger)

Endpoints are grouped into:

- **Health** – API and database availability checks.
- **Events** – creating and querying events.

### Testing POST /api/events

Sample test payloads are located in:

```text
backend/
└── examples/
    ├── ...
```

These files contain valid and invalid request examples for verifying validation and event identifier handling.

### Expected Responses

| HTTP Code | Meaning | Test Case |
|---|---|---|
| `201 Created` | Event created | Valid payload |
| `400 Bad Request` | Invalid request | Missing required field, invalid timestamp, empty `eventId`, or disallowed extra field |
| `409 Conflict` | Identifier conflict | Resending an event with an existing `eventId` |

For a valid request, the response returns the created `EventDto` object, including:

- `eventId` – identifier provided by the client or generated automatically,
- `machineId` – machine identifier,
- `timestamp` – event timestamp in UTC format,
- `severity` – event severity level,
- `code` – event code,
- `message` – event description,
- `status` – always `NEW` for a newly created event.

## 7. Troubleshooting

### PostgreSQL Connection Error

If the health endpoint returns `503`, check in order:

1. Whether the PostgreSQL container is running and `healthy`:

   ```powershell
   docker compose ps
   ```

2. Whether the PostgreSQL port is reachable:

   ```powershell
   Test-NetConnection 127.0.0.1 -Port 5433
   ```

3. Whether the environment variable contains the expected host, port, database name, user, and password:

   ```powershell
   $env:ConnectionStrings__DefaultConnection -replace ('Pass' + 'word=[^;]*'), ('Pass' + 'word=***')
   ```

### Authentication Error – 28P01

If PostgreSQL returns:

```text
password authentication failed for user "csp"
```

the password in the connection string does not match the database user password.

You can set a new password without deleting the volume or existing data:

```powershell
docker compose exec db psql -U csp -d csp
```

Then in the PostgreSQL prompt:

```sql
ALTER USER csp WITH PASSWORD 'NEW_PASSWORD';
```

Exit the prompt:

```text
\q
```

Set the same password in the backend environment variable.

**Note:** changing `POSTGRES_PASSWORD` in `.env` does not automatically update the user password in an already initialized database. PostgreSQL data is persisted in a Docker volume.

### Migration Error

If the application reports a missing `events` table, check whether migrations have been applied:

```powershell
dotnet ef migrations list
```

Then apply them:

```powershell
dotnet ef database update
```

If `dotnet ef` is not recognized, verify that the `dotnet-ef` tool is installed.

## 8. Stopping Services

To stop the PostgreSQL container:

```powershell
docker compose stop db
```

To start it again:

```powershell
docker compose start db
```

Stopping the container preserves data stored in the volume.

## AI Chat with Ollama

`POST /api/chat` accepts conversation history in the `messages` field (1 to 30 `user`/`assistant` messages, up to 4000 characters each; the last message must have the `user` role) and returns `{ "reply": "..." }`. The backend adds a snapshot of up to 10 active episodes, the 20 most recent alerts, and event statistics from the last 24 hours. System messages are constructed by the backend.

For Docker Compose, configure `OLLAMA_URL`, `OLLAMA_MODEL`, and optionally `OLLAMA_TIMEOUT_SECONDS` in `.env`; Compose loads that file and defaults to `http://host.docker.internal:11434`. When running the backend directly with `dotnet run`, `.env` is not loaded automatically: set `Ollama__Url`, `Ollama__Model`, and optionally `Ollama__TimeoutSeconds` in the process environment or `appsettings.json`. Use `http://localhost:11434` for a host process. The model must be pulled in Ollama, for example with `ollama pull qwen3:8b`. If Ollama is unavailable, the endpoint returns HTTP 503 with the message `Asystent AI jest niedostępny`. Chat uses its own `Ollama__*` settings; `Ai__*` configuration still applies to existing OpenAI-compatible reports.

Example request: `{ "messages": [{ "role": "user", "content": "What episodes are currently active?" }] }`.

## Early Warning and AI Reports

The detector analyzes complete 60-second UTC windows separately per machine. It requires five preceding baseline windows with observed machine activity and two consecutive windows above the threshold. When repeated `WARN` events occur with an incomplete baseline, it creates an `INSUFFICIENT_DATA` assessment that does not confirm degradation; its report explicitly documents the missing data, and unknown baseline and threshold values are returned as `null`. Default parameters can be overridden via `EarlyWarning__WindowSeconds`, `EarlyWarning__BaselineWindowCount`, `EarlyWarning__RequiredConsecutiveWindows`, `EarlyWarning__ThresholdAdditive`, `EarlyWarning__ThresholdMultiplier`, and `EarlyWarning__RuleVersion`.

Reports are generated through an OpenAI Chat Completions-compatible HTTP endpoint. Configure `Ai__Endpoint`, `Ai__Model`, and `Ai__ApiKey` (in Docker Compose: `AI_ENDPOINT`, `AI_MODEL`, `AI_API_KEY`). Each report version stores a snapshot of the bounded evidence used during generation. When the provider is unconfigured or returns an invalid response, the episode remains accessible and the report records status `UNAVAILABLE` or `GENERATION_FAILED`.

Episodes and reports are retrieved via `GET /api/early-warnings`, `GET /api/early-warnings/{episodeId}`, `GET /api/early-warnings/{episodeId}/reports`, and `GET /api/early-warnings/{episodeId}/reports/{version}`.
