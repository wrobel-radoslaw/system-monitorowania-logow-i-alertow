# M2 End-to-End Acceptance Record

- **Verification date:** `2026-12-01`
- **Base `main` commit:** `67ff1f2` (after PR `#14`)
- **Acceptance result:** **PASS (5/5 criteria)**
- **Record type:** Historical engineering verification. The results below describe the observed system state on the verification date.

## 1. Acceptance criteria results

- **AC 1 - Compose services and health checks: PASS.** `db`, `api`, and `webhook-stub` reported `healthy`; `frontend` was running. `GET /api/health` returned `200` with `status: healthy` and `database: connected`.
- **AC 2 - CRITICAL event through generator, database, and UI: PASS with workaround for DEF-M2-01.** After manually running `dotnet ef database update`, the generator command (`--scenario critical-once --machine cnc-03 --with-event-id`) received `HTTP 201` for `eventId=d11446c9-c8e8-4003-8a99-34441f9b2a79`. `GET /api/events/{eventId}` confirmed `status=NEW`, and the event appeared in the `Logs` view at `127.0.0.1:5173`.
- **AC 3 - API-backed filters and status change: PASS.** UI filters (`Logs` -> `More filters` -> `Status: ACKNOWLEDGED` and `RESOLVED`) returned API data. The event `d11446c9-c8e8-4003-8a99-34441f9b2a79` was changed to `ACKNOWLEDGED` from its details view; the state persisted after a page refresh (`F5`).
- **AC 4 - Alert visibility and webhook receipt: PASS.** The `ERROR_CRITICAL` alert appeared in the `Alerts` view using `GET /api/alerts`, with delivery state `SENT`. The local webhook stub captured the payload with `responseStatus=200`, `valid=true`, and `errors=[]`. Verification used the frontend integration from the M2 Alerts work.
- **AC 5 - Findings and ownership recorded: PASS.** Three defects were documented with severity and responsible engineering area. All three were resolved in subsequent pull requests; the descriptions below preserve the historical findings from this verification.

## 2. Defects found and subsequent resolution

- **DEF-M2-01 [HIGH] - Natalia Filak, Backend.** At verification time, `backend/Program.cs` did not apply EF Core migrations when the `api` container started. Migrations from PR `#12` (`AddAlertAttemptsAndUniqueIndex`, `AddAlertLastHttpStatus`) were therefore missing, causing PostgreSQL error `42703: column a.attempts does not exist` in `POST /api/events`, `GET /api/alerts`, and `AlertDispatcherService`. **Resolved in a subsequent pull request.** The current application applies migrations automatically at startup.
- **DEF-M2-02 [MEDIUM] - Natalia Filak, Backend.** At verification time, `IsDatabaseUnavailable` in `backend/Program.cs` mapped a missing-column error (`42703`) to `503 Service Unavailable`, although `GET /api/health` returned `200`. The health/error classification was corrected in subsequent backend work. **Resolved in a subsequent pull request.**
- **DEF-M2-03 [HIGH] - Viktoriia Kaspryk, Frontend.** At verification time, `frontend/src/features/alerts/pages/AlertsPage.tsx` used static `fakeAlerts` instead of loading `GET /api/alerts`. **Resolved in a subsequent pull request** by connecting the Alerts view to the live API.

## 3. Verification evidence (2026-12-01)

- **Migrations present before the test:** `20261102195602_CreateEvents`, `20261103163600_CreateAlerts`, `20261117223214_AddAlertAttemptsAndUniqueIndex`, and `20261117230849_AddAlertLastHttpStatus`.
- **Event:** `eventId=d11446c9-c8e8-4003-8a99-34441f9b2a79`, `machineId=cnc-03`, `severity=CRITICAL`, `code=EMERGENCY_STOP`, and `status=NEW` before the UI transition to `ACKNOWLEDGED`. The new status persisted after refresh.
- **Alert API:** `alertId=6b017679-90f2-49e4-a8e3-83049f1209f7`, `ruleName=ERROR_CRITICAL`, `deliveryStatus=SENT`, `attempts=1`, and `lastHttpStatus=200`.
- **Webhook stub:** received `POST /webhook` with `responseStatus=200`, `valid=true`, and `errors=[]`.

This record is retained as a traceable M2 verification artifact. It is not a statement that the three listed defects remain open in the current release.
