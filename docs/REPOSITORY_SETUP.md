# Repository Setup

This guide describes how to obtain the repository and prepare a local development environment for the current full-stack application.

## Prerequisites

- Git and access to the repository.
- Docker with Docker Compose v2 for the complete stack.
- Python 3.12+ for host-side generator, repository, and browser E2E commands.
- .NET 10 SDK for backend development and API integration tests.
- Node.js 22 for frontend development and tests.

The API and frontend can be run in containers; host SDKs are optional when using the Compose stack only.

## Clone or update the repository

```powershell
Set-Location "$env:USERPROFILE\Documents\GitHub"
git clone https://github.com/wrobel-radoslaw/system-monitorowania-logow-i-alertow.git
Set-Location .\system-monitorowania-logow-i-alertow
```

For an existing clone:

```powershell
git checkout main
git pull --ff-only origin main
```

## Configure the local environment

Create `.env` from the tracked example:

```powershell
Copy-Item .env.example .env
```

Set a non-empty local `POSTGRES_PASSWORD`. Keep the `.env` file out of Git. The default AI report configuration is intentionally inactive until `AI_API_KEY` is supplied. The local chat endpoint separately uses `OLLAMA_URL`, `OLLAMA_MODEL`, and `OLLAMA_TIMEOUT_SECONDS`.

The example defaults publish the API, frontend, and webhook stub on `127.0.0.1`. PostgreSQL uses a Docker-assigned host port and is not published on a fixed port.

## Start and verify the application

```powershell
docker compose up --build -d
docker compose ps
```

Wait for `db`, `api`, and `webhook-stub` to become healthy. Verify the API with:

```powershell
Invoke-WebRequest http://127.0.0.1:5136/api/health
```

Open the operator UI at `http://127.0.0.1:5173` and Swagger UI at `http://127.0.0.1:5136/swagger`.

To stop the services while retaining database data:

```powershell
docker compose down
```

Use `docker compose down -v` only when intentionally deleting the database volume.

## Local development

- Backend setup, configuration, migration behavior, API endpoints, and tests: [`../backend/README.md`](../backend/README.md).
- Frontend setup, scripts, live API views, and architecture: [`../frontend/README.md`](../frontend/README.md).
- Branch and pull request workflow: [`../CONTRIBUTING.md`](../CONTRIBUTING.md).
