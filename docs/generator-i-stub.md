# Event generator and webhook stub

Details moved from the main README. A short usage summary for running in a container is in the [README](../README.md#generating-events).

Commands that start with `python ...` work as written when the interpreter is called `python` (Windows). On Linux and macOS, use `python3`. The `docker compose --profile generator run --rm event-generator ...` variant needs no Python on your machine and behaves the same on every system. You can pass the API address with `--api-url` instead of the `API_URL` environment variable.

## Event generator

The generator uses only the Python standard library. By default it works offline and writes JSON to stdout or to a file. With `--send`, it posts events to `POST {API_URL}/api/events`.

```bash
python tools/event-generator/generate_events.py --count 20
python tools/event-generator/generate_events.py --count 100 --seed 1 --output events.json
python tools/event-generator/generate_events.py --help
```

`--count` sets the number of events, `--seed` makes the output reproducible, `--start` sets the first timestamp (ISO 8601 with a time zone), `--with-event-id` adds an optional `eventId`, and `--output` names a file. Timestamps are written in UTC with a `Z` suffix. The payload has no `status` field.

Sample data is in `fixtures/events.sample.json`. The generator and the fixture use fields that match the `CreateEventRequest` schema: `machineId`, `timestamp`, `severity`, `code`, and `message` are required; `eventId` is optional. The `status` field is not part of the create request.

### Sending to the API

The API address comes from `--api-url`, the `API_URL` variable, or the default `http://127.0.0.1:5136`. Each event is sent in a separate request. Successful (`2xx`) responses are printed to stdout. HTTP errors are printed to stderr with the response code and the `ProblemDetails` message. Headers and credentials from the address are never printed.

```bash
python tools/event-generator/generate_events.py --send --count 20 --interval 1
python tools/event-generator/generate_events.py --send --forever --interval 5
python tools/event-generator/generate_events.py --send --scenario critical-once
```

- The default mode (`--scenario random`) picks events from at least 3 machines and all severity levels. When sending without `--start`, each event gets the current UTC time.
- `--interval` sets the pause in seconds between sends, `--count` sets the number of events, and `--forever` sends without a limit until you stop it (Ctrl+C).
- `critical-once` sends exactly one controlled `CRITICAL` event (for `press-01` by default; change it with `--machine`).
- An API address that contains credentials (`user:pass@`) is rejected with exit code `2`.
- Exit codes: `0` when all events were accepted; `1` when at least one HTTP error occurred or the output file could not be written; `2` for invalid arguments; `3` when the API cannot be reached; `130` when interrupted with Ctrl+C.

### Scenarios for early warning

The `normal`, `warn-spike`, and `gradual-degradation` scenarios generate events for all four machines in full 60 s windows. The same `--seed` and `--start` produce an identical sequence. The same `--seed` with a different `--start` produces the same relative times, but different `eventId` values.

- `normal`: normal operation only (`INFO` and occasional `WARN`).
- `warn-spike`: normal operation with one short spike of `WARN` in one window, and no `ERROR`.
- `gradual-degradation`: at least 5 full windows of normal operation (`--baseline-windows`, default 6). Then the number of `WARN` events with one code (`--warn-code`) grows in consecutive windows (`--degradation-windows`, from 4 to 20, default 5; the minimum of 4 guarantees that an early warning episode opens before the `ERROR`). Finally, one `ERROR` appears.

`--ground-truth` writes a separate JSON file with the seed, scenario, parameters, machine, `WARN` code, the start of the degradation, and the time and `eventId` of the first `ERROR`. Ground truth is never included in API payloads.

```bash
python tools/event-generator/generate_events.py --scenario gradual-degradation --seed 7 --output events.json --ground-truth ground-truth.json
python tools/event-generator/generate_events.py --send --scenario gradual-degradation --seed 7 --start 2026-11-17T08:00:00Z --ground-truth ground-truth.json
```

Sending the same scenario again with the same `--seed` and `--start` produces the same `eventId` values, so the API responds with `409`. For another run, use a different `--start`.

### Generator in Docker Compose

The `event-generator` service is in the `generator` profile. It publishes no ports and sends events to `http://api:8080` on the Compose network, after the API reports `healthy`. Without `--send`, the container only prints JSON to stdout.

```bash
docker compose --profile generator run --rm event-generator --send --scenario critical-once
docker compose --profile generator run --rm event-generator --send --count 10 --interval 1
docker compose --profile generator run --rm event-generator --send --scenario gradual-degradation --seed 7 --start 2026-11-17T08:00:00Z
```

## Webhook stub

[`tools/webhook-stub/webhook_stub.py`](../tools/webhook-stub/webhook_stub.py) is a local receiver for alerts, written only with the Python standard library. It accepts `POST /webhook` with a `WebhookPayload` body defined in [`docs/openapi.yaml`](openapi.yaml). It checks required fields, rejects unknown fields, validates the `ruleName` and `severity` values and the `triggeredAt` format, and writes each request as one JSON line to stdout. It makes no outgoing connections.

- A valid payload gets the status set in `WEBHOOK_STUB_RESPONSE_STATUS` (`200`, `400`, or `503`; default `200`).
- Invalid JSON or a payload that does not match the contract always gets `400` with a list of errors. A body larger than 64 KiB gets `413`.
- `GET /health` returns `200` and is used by the Compose healthcheck.
- `GET /requests` returns the last 200 received requests. `DELETE /requests` clears that list.
- `PUT /config/response-status` with the body `{"status": 503}` changes the response code without restarting the container.

To run it outside Docker (default address `127.0.0.1:8090`):

```bash
python tools/webhook-stub/webhook_stub.py
python tools/webhook-stub/webhook_stub.py --port 8090 --status 503
```

In Compose, set the response code in your local `.env` (for example `WEBHOOK_STUB_RESPONSE_STATUS=503`) and apply it with `docker compose up -d webhook-stub`. To follow the received alerts:

```bash
docker compose logs -f webhook-stub
```

You can view recent requests in a browser at `http://localhost:8090/requests`. You can also change the response code at runtime with a `PUT /config/response-status` request with the body `{"status": 503}`. That needs an HTTP client; setting `WEBHOOK_STUB_RESPONSE_STATUS` in `.env` is simpler.

If `WEBHOOK_STUB_PORT` has a different value, use that port instead of `8090`.
