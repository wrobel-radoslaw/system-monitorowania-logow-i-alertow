import json
import os
import pathlib
import shutil
import time
import unittest
import urllib.request
import uuid

try:
    from playwright.sync_api import sync_playwright
except ImportError:
    sync_playwright = None


def http_json(method, url, payload=None, timeout=10):
    data = None
    headers = {"Accept": "application/json"}
    if payload is not None:
        data = json.dumps(payload).encode("utf-8")
        headers["Content-Type"] = "application/json"
    req = urllib.request.Request(url, data=data, headers=headers, method=method)
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        body = resp.read().decode("utf-8")
        return resp.status, (json.loads(body) if body else None)


def find_browser_executable():
    explicit = os.environ.get("E2E_BROWSER_EXECUTABLE", "").strip()
    if explicit and pathlib.Path(explicit).is_file():
        return explicit

    for binary in ("msedge", "chrome", "chromium", "chromium-browser"):
        found = shutil.which(binary)
        if found:
            return found

    windows_candidates = [
        r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
        r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
        r"C:\Program Files\Google\Chrome\Application\chrome.exe",
        r"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
    ]
    for candidate in windows_candidates:
        if pathlib.Path(candidate).is_file():
            return candidate

    return None


class CriticalFlowBrowserE2ETest(unittest.TestCase):
    def setUp(self):
        self.base_url = os.environ.get("E2E_BASE_URL", "http://127.0.0.1:5173").rstrip("/")
        self.api_url = os.environ.get("E2E_API_URL", "http://127.0.0.1:5136").rstrip("/")
        self.stub_url = os.environ.get("E2E_WEBHOOK_STUB_URL", "http://127.0.0.1:8090").rstrip("/")
        self.required = os.environ.get("E2E_REQUIRED", "0") == "1"

        if sync_playwright is None:
            msg = "Playwright is not installed. Install with: python -m pip install -r tests/e2e/requirements.txt"
            if self.required:
                self.fail(msg)
            self.skipTest(msg)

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

    def test_critical_event_dashboard_alert_and_status_change(self):
        event_id = f"e2e-crit-{uuid.uuid4()}"
        message = f"E2E critical check {event_id}"

        status_code, created = http_json(
            "POST",
            f"{self.api_url}/api/events",
            {
                "eventId": event_id,
                "machineId": "cnc-03",
                "timestamp": "2026-12-01T10:15:00Z",
                "severity": "CRITICAL",
                "code": "E2E_EMERGENCY_STOP",
                "message": message,
            },
        )
        self.assertEqual(status_code, 201)
        self.assertEqual(created["status"], "NEW")

        # Verify backend alert generation and local webhook-stub delivery.
        matched_alert = None
        matched_stub_req = None
        deadline = time.time() + 15.0
        while time.time() < deadline:
            _, alerts = http_json("GET", f"{self.api_url}/api/alerts")
            matched_alert = next((a for a in (alerts or []) if a.get("eventId") == event_id), None)
            _, stub_data = http_json("GET", f"{self.stub_url}/requests")
            matched_stub_req = next(
                (r for r in (stub_data or {}).get("requests", []) if (r.get("payload") or {}).get("eventId") == event_id),
                None,
            )
            if matched_alert and matched_alert.get("deliveryStatus") == "SENT" and matched_stub_req:
                break
            time.sleep(0.5)

        self.assertIsNotNone(matched_alert, f"Alert for {event_id} was not created in GET /api/alerts")
        self.assertEqual(matched_alert["deliveryStatus"], "SENT")
        self.assertIsNotNone(matched_stub_req, f"Webhook payload for {event_id} did not reach webhook-stub")
        self.assertTrue(matched_stub_req["valid"])

        headless = os.environ.get("E2E_HEADLESS", "1") != "0"
        executable = find_browser_executable()

        with sync_playwright() as p:
            launch_kwargs = {"headless": headless}
            if executable:
                launch_kwargs["executable_path"] = executable
            browser = p.chromium.launch(**launch_kwargs)
            try:
                context = browser.new_context(viewport={"width": 1440, "height": 900})
                page = context.new_page()

                # 1. Open dashboard and verify the CRITICAL event on Logs view.
                page.goto(f"{self.base_url}/events", wait_until="networkidle")
                page.get_by_role("button", name="Critical").click()

                event_link = page.locator(f'a[title="{message} ({event_id})"]')
                event_link.wait_for(state="visible", timeout=10000)

                # 2. Navigate to Alerts view and verify the generated alert is displayed in UI.
                nav = page.get_by_role("navigation", name="Main")
                nav.get_by_role("link", name="Alerts").click()
                page.wait_for_url("**/alerts", timeout=5000)

                alerts_main = page.locator("main")
                try:
                    page.wait_for_function(
                        "() => !document.querySelector('main').innerText.includes('Loading')",
                        timeout=10000,
                    )
                except Exception:
                    pass
                alerts_text = alerts_main.inner_text(timeout=5000)
                self.assertTrue(
                    event_id in alerts_text or "cnc-03" in alerts_text,
                    f"Alert for eventId '{event_id}' (machine 'cnc-03') is not visible in UI /alerts view. "
                    f"Displayed text: {alerts_text[:240]!r}",
                )

                # 3. Return to Logs, open event details, and change status NEW -> ACKNOWLEDGED.
                nav.get_by_role("link", name="Events").click()
                page.get_by_role("button", name="Critical").click()
                event_link = page.locator(f'a[title="{message} ({event_id})"]')
                event_link.wait_for(state="visible", timeout=10000)
                event_link.click()

                page.wait_for_url(f"**/events/{event_id}*", timeout=5000)
                ack_button = page.get_by_role("button", name="Acknowledge")
                ack_button.wait_for(state="visible", timeout=5000)
                ack_button.click()

                page.get_by_text("Acknowledged").wait_for(state="visible", timeout=5000)
                page.reload(wait_until="networkidle")
                page.get_by_text("Acknowledged").wait_for(state="visible", timeout=5000)
            finally:
                browser.close()

        _, stored_event = http_json("GET", f"{self.api_url}/api/events/{event_id}")
        self.assertEqual(stored_event["status"], "ACKNOWLEDGED")


if __name__ == "__main__":
    unittest.main(verbosity=2)
