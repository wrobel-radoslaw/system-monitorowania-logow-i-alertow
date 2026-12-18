# End-to-End Verification & Local Walkthrough Runbook (`v1.0.0`)

This runbook verifies the baseline event-to-webhook flow and the early-warning/report extension using the local Docker Compose stack. All generated telemetry is synthetic (`press-01`, `lathe-02`, `cnc-03`, and `conveyor-04`). These scenarios validate software behavior; they do not prove prediction of failures in physical machinery.

## 1. Start from a clean local environment

1. Create `.env` from `.env.example` and set a non-empty local `POSTGRES_PASSWORD`. Keep the file untracked.
2. Leave `AI_API_KEY` empty to verify the `UNAVAILABLE` state, or configure a valid provider key to verify report generation. Do not put credentials in screenshots or logs.
3. Build and start the stack:

   ```bash
   docker compose up --build -d
   docker compose ps
   ```

4. Confirm `db`, `api`, and `webhook-stub` are healthy. Check `http://127.0.0.1:5136/api/health` returns `200` and open the UI at `http://127.0.0.1:5173`.

Use a new database volume for a fully isolated run, or choose timestamps later than every event already stored. The event generator rejects duplicate IDs and the early-warning detector evaluates event-time windows.

## 2. Verify event triage and critical alert delivery

1. Generate one controlled critical event:

   ```bash
   docker compose --profile generator run --rm event-generator --send --scenario critical-once --machine press-01 --with-event-id
   ```

2. In the **Events** view, filter for `press-01` and `CRITICAL`, open the event, and verify its details. Move the status from `NEW` to `ACKNOWLEDGED`, then to `RESOLVED`. Refresh the page and confirm the persisted state remains unchanged.
3. In **Alerts** or `GET http://127.0.0.1:5136/api/alerts`, verify the `ERROR_CRITICAL` alert and its delivery state.
4. Open `http://127.0.0.1:8090/requests` and verify the webhook stub captured the alert payload. The default successful response should result in `deliveryStatus: SENT`.

## 3. Verify normal baseline and gradual degradation

The generator emits activity for all four machines during the `normal` and `gradual-degradation` scenarios. Use the same target machine and adjacent time ranges so the detector has recent baseline activity.

1. Generate normal activity for `conveyor-04`:

   ```bash
   docker compose --profile generator run --rm event-generator --send --scenario normal --machine conveyor-04 --seed 1 --start 2026-12-20T07:00:00Z
   ```

   Verify `GET http://127.0.0.1:5136/api/early-warnings` does not contain a confirmed episode for the normal baseline.

2. Generate gradual degradation immediately after the normal sequence:

   ```bash
   python tools/event-generator/generate_events.py --send --scenario gradual-degradation --machine conveyor-04 --seed 7 --start 2026-12-20T07:11:00Z --ground-truth gradual-degradation-ground-truth.json
   ```

   Inspect `GET http://127.0.0.1:5136/api/early-warnings` or the **Reports** view. Confirm the early-warning episode appears before the first synthetic `ERROR` recorded in the ground-truth file.

3. Inspect the episode details and report history:

   - **Backend evidence:** `machineId`, episode status, `ruleVersion`, baseline average, frozen threshold, current and per-window `WARN` counts, timestamps, and exact `sourceEventIds`.
   - **AI narrative:** report `version: 1`, including `summary`, `hypotheses`, `recommendedChecks`, and `dataLimitations`. Keep hypotheses visibly distinct from backend facts.

4. Add more `WARN` events in the next complete window, after the generated scenario finishes (the default scenario ends at `2026-12-20T07:21:59Z`):

   ```bash
   python tools/event-generator/generate_events.py --send --scenario normal --machine conveyor-04 --seed 19 --start 2026-12-20T07:22:00Z
   ```

   The seeded normal sequence adds subsequent activity, including additional `WARN` events, for the same machine. Re-query the episode and its report history. Confirm the backend adds the new source IDs, retains the frozen baseline and threshold, and appends a new report version when the episode evidence changes.

## 4. Verify insufficient data and AI failure states

- Use a fresh machine history or a run without five preceding complete baseline windows. Confirm the API reports `INSUFFICIENT_DATA`, with `baselineWarnAverage` and `threshold` set to `null`. The generated narrative must state that degradation is unconfirmed and explain the missing history.
- Remove or omit `AI_API_KEY` and restart the API. Confirm new report records use `UNAVAILABLE` and contain no generated narrative. Event ingestion and `ERROR`/`CRITICAL` alert delivery must continue.
- For provider failure handling, configure a controlled HTTP stub to return an error, delay past the timeout, or return malformed JSON. Confirm the report transitions to `GENERATION_FAILED` and is not presented as `READY`.

## 5. Verify contextual chat with Ollama

When Ollama is available on the host, ensure `OLLAMA_URL`, `OLLAMA_MODEL`, and `OLLAMA_TIMEOUT_SECONDS` are configured in `.env`, and that the selected model has been pulled locally. Submit a request to `POST http://127.0.0.1:5136/api/chat` with a final `user` message. Confirm the response contains a `reply` grounded in the read-only snapshot of active episodes, recent alerts, and 24-hour event statistics. When Ollama is unavailable, the endpoint should return `503 Service Unavailable`.

## 6. Stop the stack

```bash
docker compose down --remove-orphans
```

Add `-v` only when intentionally removing the local PostgreSQL data volume.
