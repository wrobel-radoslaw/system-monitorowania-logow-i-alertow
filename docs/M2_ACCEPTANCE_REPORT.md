# Raport odbioru M2: pełny przepływ zdarzenia

- **Karta Trello:** `M2: QA - Odbiór pełnego przepływu zdarzenia`
- **Data odbioru:** `2026-12-01`
- **Commit bazowy (`main`):** `67ff1f2` (po PR `#14`)
- **Status odbioru:** **CONDITIONAL FAIL / PARTIAL PASS (4/5 AC)**

## 1. Wyniki kryteriów akceptacji (AC)

- **AC 1 (Compose i healthchecki) - PASS:** `db` (`healthy`), `api` (`healthy`), `webhook-stub` (`healthy`), `frontend` (`Up`); `GET /api/health` zwróciło `200` (`status: healthy`, `database: connected`).
- **AC 2 (Generator CRITICAL -> DB -> UI Logs) - PASS (z obejściem DEF-M2-01):** po ręcznym `dotnet ef database update` generator (`--scenario critical-once --machine cnc-03 --with-event-id`) zwrócił `HTTP 201` dla `eventId=d11446c9-c8e8-4003-8a99-34441f9b2a79`; rekord potwierdzony przez `GET /api/events/{eventId}` (`status=NEW`) i widoczny na liście `Logs` w UI (`127.0.0.1:5173`).
- **AC 3 (Filtry i zmiana statusu na danych API) - PASS:** filtry w UI (`Logs` -> `More filters` -> `Status: ACKNOWLEDGED` 1/1 oraz `RESOLVED` 5/5) działają na danych API; zmiana statusu zdarzenia `d11446c9-c8e8-4003-8a99-34441f9b2a79` na `ACKNOWLEDGED` w widoku szczegółów UI działa i utrzymuje się po odświeżeniu strony (`F5`).
- **AC 4 (Alert w UI i odbiór w webhook-stub) - FAIL (UI Alerts):** backend i stub **PASS** (`alertId=6b017679-90f2-49e4-a8e3-83049f1209f7`, `ruleName=ERROR_CRITICAL`, `deliveryStatus=SENT`, `attempts=1`, `lastHttpStatus=200`; stub `GET /requests` potwierdził `responseStatus=200`, `valid=true`, `errors=[]`); zakładka `Alerts` w UI **FAIL** (wyświetla statyczne mocki `fakeAlerts` - DEF-M2-03).
- **AC 5 (Raport i jawni właściciele błędów) - PASS:** lista wykrytych defektów bez maskowania poniżej.

## 2. Wykryte defekty (właściciele)

- **DEF-M2-01 [HIGH] (Natalia Filak - Backend):** `backend/Program.cs` nie uruchamia migracji EF Core przy starcie kontenera `api`. Brak migracji z PR `#12` (`AddAlertAttemptsAndUniqueIndex`, `AddAlertLastHttpStatus`) powodował błąd PostgreSQL `42703: column a.attempts does not exist` przy `POST /api/events`, `GET /api/alerts` i w `AlertDispatcherService`.
- **DEF-M2-02 [MEDIUM] (Natalia Filak - Backend / karta `M3: Backend - Dokumentacja OpenAPI i spójne błędy`):** `IsDatabaseUnavailable` w `backend/Program.cs` zwraca `503 Service Unavailable` dla błędu braku kolumny `42703`, mimo że `GET /api/health` zwraca `200`.
- **DEF-M2-03 [HIGH] (Viktoriia Kaspryk - Frontend / karta `M2: Frontend - Lista alertów i status dostawy`):** `frontend/src/features/alerts/pages/AlertsPage.tsx` nadal korzysta ze statycznych danych `fakeAlerts` i nie pobiera alertów z `GET /api/alerts`.

## 3. Dowody z przebiegu (2026-12-01)

- **Migracje zastosowane przed testem:** `20261102195602_CreateEvents`, `20261103163600_CreateAlerts`, `20261117223214_AddAlertAttemptsAndUniqueIndex`, `20261117230849_AddAlertLastHttpStatus`.
- **Zdarzenie:** `eventId=d11446c9-c8e8-4003-8a99-34441f9b2a79`, `machineId=cnc-03`, `severity=CRITICAL`, `code=EMERGENCY_STOP`, `status=NEW` -> zmiana w UI na `ACKNOWLEDGED` (utrwalona po `F5`).
- **Alert API:** `alertId=6b017679-90f2-49e4-a8e3-83049f1209f7`, `ruleName=ERROR_CRITICAL`, `deliveryStatus=SENT`, `attempts=1`, `lastHttpStatus=200`.
- **Webhook-stub:** `POST /webhook`, `responseStatus=200`, `valid=true`, `errors=[]`.
