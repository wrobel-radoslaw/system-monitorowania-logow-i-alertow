import json
import os
import pathlib
import re
import sys
import time
import unittest
import urllib.error
import urllib.request
import uuid
from datetime import datetime, timedelta, timezone

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "event-generator"))
import generate_events as generator


def http_json(method, url, payload=None, timeout=10):
    data = None
    headers = {"Accept": "application/json"}
    if payload is not None:
        data = json.dumps(payload).encode("utf-8")
        headers["Content-Type"] = "application/json"
    req = urllib.request.Request(url, data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            body = resp.read().decode("utf-8")
            return resp.status, (json.loads(body) if body else None)
    except urllib.error.HTTPError as exc:
        body = exc.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"{method} {url} returned HTTP {exc.code}: {body}") from exc


def parse_utc(value):
    normalized = re.sub(r"(\.\d{6})\d+", r"\1", value.strip()).replace("Z", "+00:00")
    return datetime.fromisoformat(normalized).astimezone(timezone.utc)


class EarlyWarningFlowE2ETest(unittest.TestCase):
    def setUp(self):
        self.api_url = os.environ.get("E2E_API_URL", "http://127.0.0.1:5136").rstrip("/")
        self.stub_url = os.environ.get("E2E_WEBHOOK_STUB_URL", "http://127.0.0.1:8090").rstrip("/")
        self.required = os.environ.get("E2E_REQUIRED", "0") == "1"
        self.expect_ai_ready = os.environ.get("E2E_EXPECT_AI_READY", "0") == "1"

        try:
            status, health = http_json("GET", f"{self.api_url}/api/health", timeout=3)
            if status != 200 or (health or {}).get("status") != "healthy":
                raise RuntimeError(f"Unexpected health response: {status} {health}")
            http_json("DELETE", f"{self.stub_url}/requests", timeout=3)
        except Exception as exc:
            msg = f"Local Compose stack is not reachable ({exc}). Start with: docker compose up --build -d"
            if self.required:
                self.fail(msg)
            self.skipTest(msg)

    def pick_clean_machine_and_start(self):
        _, episodes = http_json("GET", f"{self.api_url}/api/early-warnings")
        used_machines = {
            ep.get("machineId")
            for ep in (episodes or [])
            if ep.get("status") in ("OPEN", "INSUFFICIENT_DATA")
        }
        machine = next((m for m in reversed(generator.MACHINES) if m not in used_machines), None)
        if machine is None:
            self.skipTest("All generator machines already have open episodes in the target database.")

        _, events_page = http_json("GET", f"{self.api_url}/api/events?page=1&pageSize=1")
        items = (events_page or {}).get("items") or []
        base = datetime.now(timezone.utc).replace(second=0, microsecond=0) + timedelta(minutes=2)
        if items:
            latest = parse_utc(items[0]["timestamp"]).replace(second=0, microsecond=0) + timedelta(minutes=2)
            if latest > base:
                base = latest
        return machine, base

    def post_events(self, events):
        for ev in events:
            status, _ = http_json("POST", f"{self.api_url}/api/events", ev)
            self.assertEqual(status, 201)

    def test_early_warning_scenario_and_alert_isolation(self):
        machine, normal_start = self.pick_clean_machine_and_start()

        # Negative scenario: normal operation must not open an episode.
        normal_events, _ = generator.scenario("normal", seed=1, start=normal_start, machine=machine)
        self.post_events(normal_events)

        _, episodes_after_normal = http_json("GET", f"{self.api_url}/api/early-warnings")
        self.assertFalse(any(ep.get("machineId") == machine for ep in (episodes_after_normal or [])))

        # Positive scenario: gradual degradation must open before firstError.
        gd_start = parse_utc(normal_events[-1]["timestamp"]).replace(second=0, microsecond=0) + timedelta(minutes=2)
        gd_events, truth = generator.scenario("gradual-degradation", seed=7, start=gd_start, machine=machine)
        sent_by_id = {ev["eventId"]: ev for ev in gd_events}
        self.post_events(gd_events)

        _, episodes = http_json("GET", f"{self.api_url}/api/early-warnings")
        matched = [ep for ep in (episodes or []) if ep.get("machineId") == machine]
        self.assertEqual(len(matched), 1)
        episode = matched[0]

        self.assertEqual(episode["status"], "OPEN")
        self.assertEqual(episode["ruleVersion"], "1.0")

        first_error_at = parse_utc(truth["firstError"]["timestamp"])
        detected_at = parse_utc(episode["detectedAt"])
        lead_time_seconds = int((first_error_at - detected_at).total_seconds())
        self.assertGreater(lead_time_seconds, 0)

        source_ids = episode["sourceEventIds"]
        self.assertTrue(source_ids)
        self.assertEqual(len(source_ids), len(set(source_ids)))
        for event_id in source_ids:
            self.assertIn(event_id, sent_by_id)
            self.assertEqual(sent_by_id[event_id]["machineId"], machine)
            self.assertEqual(sent_by_id[event_id]["severity"], "WARN")

        # Reports reach a terminal state and never invent a summary on UNAVAILABLE/GENERATION_FAILED.
        reports = []
        deadline = time.time() + float(os.environ.get("E2E_AI_REPORT_TIMEOUT_SECONDS", "180"))
        while time.time() < deadline:
            _, reports = http_json("GET", f"{self.api_url}/api/early-warnings/{episode['episodeId']}/reports")
            if reports and all(r.get("status") not in ("GENERATION_PENDING", "GENERATING") for r in reports):
                break
            time.sleep(0.5)

        self.assertGreaterEqual(len(reports), 1)
        for report in reports:
            expected_statuses = ("READY",) if self.expect_ai_ready else ("READY", "UNAVAILABLE", "GENERATION_FAILED")
            self.assertIn(report["status"], expected_statuses)
            if report["status"] == "READY":
                self.assertTrue(report.get("summary"))
            else:
                self.assertIsNone(report.get("summary"))

        # Critical alert dispatch and webhook delivery continue to work regardless of AI availability.
        critical_id = f"e2e-ew-crit-{uuid.uuid4()}"
        crit_status, _ = http_json(
            "POST",
            f"{self.api_url}/api/events",
            {
                "eventId": critical_id,
                "machineId": machine,
                "timestamp": (first_error_at + timedelta(minutes=1)).strftime("%Y-%m-%dT%H:%M:%SZ"),
                "severity": "CRITICAL",
                "code": "OVERHEAT_SHUTDOWN",
                "message": "E2E critical check after early warning scenario",
            },
        )
        self.assertEqual(crit_status, 201)

        delivered = None
        stub_match = None
        deadline = time.time() + 15.0
        while time.time() < deadline:
            _, alerts = http_json("GET", f"{self.api_url}/api/alerts")
            delivered = next(
                (a for a in (alerts or []) if a.get("eventId") == critical_id and a.get("deliveryStatus") == "SENT"),
                None,
            )
            _, stub_data = http_json("GET", f"{self.stub_url}/requests")
            stub_match = next(
                (
                    r
                    for r in (stub_data or {}).get("requests", [])
                    if (r.get("payload") or {}).get("eventId") == critical_id
                ),
                None,
            )
            if delivered and stub_match:
                break
            time.sleep(0.5)

        self.assertIsNotNone(delivered, f"Alert for {critical_id} did not reach SENT status")
        self.assertIsNotNone(stub_match, f"Webhook stub did not receive alert for {critical_id}")


if __name__ == "__main__":
    unittest.main()