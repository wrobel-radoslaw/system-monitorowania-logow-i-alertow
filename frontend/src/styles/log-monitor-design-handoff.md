# Frontend Design System and Layout Notes

This document records the design constraints implemented by the React operator interface. The source of truth for color tokens is `src/styles/index.css`; reusable layout and navigation components live under `src/app/layout/` and `src/shared/ui/`.

## 1. Theme and color tokens

The interface supports dark and light themes through `data-theme` on the root HTML element. Dark is the default. The selected theme is persisted in `localStorage` and applied before the first paint.

| Token | Dark theme | Light theme | Use |
|---|---|---|---|
| `bg` | `#000000` | `#ffffff` | Main application background |
| `surface` | `#0b0b0b` | `#fafafa` | Cards and raised surfaces |
| `surface2` | `#141414` | `#f2f2f2` | Nested surfaces and secondary message bubbles |
| `border` | `#222222` | `#e4e4e7` | Dividers, outlines, and card borders |
| `text` | `#ffffff` | `#0a0a0a` | Primary text |
| `muted` | `#a3a3a3` | `#52525b` | Secondary text and metadata |
| `hover` | `#121212` | `#f4f4f5` | Hover surfaces |
| `accent` | `#22c55e` | `#15803d` | Active navigation and primary actions |
| `danger` | `#f87171` | `#b91c1c` | Error and critical states |
| `warn` | `#fbbf24` | `#a16207` | Warning states |
| `info` | `#60a5fa` | `#1d4ed8` | Informational states |

Use the Tailwind utilities generated from these tokens (`bg-bg`, `bg-surface`, `text-text`, `text-muted`, `border-border`, `text-accent`, and status colors). Do not introduce one-off colors when an existing token covers the use case.

Typography uses `'Segoe UI', system-ui, -apple-system, sans-serif`. Machine IDs, event IDs, timestamps, and log-oriented values use a monospace stack (`ui-monospace`, `SFMono-Regular`, `Consolas`, monospace). A visible focus ring is required for keyboard navigation.

## 2. Application shell and responsive behavior

Breakpoints are centralized in `src/shared/lib/useDevice.ts`:

- **Desktop (1024px and wider):** fixed-width left sidebar and a scrollable main content area.
- **Tablet (768px-1023px):** top bar, horizontal main navigation, slide-out navigation drawer, and a scrollable content area.
- **Mobile (767px and narrower):** top bar and slide-out navigation drawer. There is no bottom navigation bar.

The compact shell uses viewport-height layout. The content area scrolls independently; the drawer closes on navigation, backdrop interaction, its close control, and Escape. Preserve focus behavior when the drawer closes.

Navigation uses the same active-state treatment across the sidebar and horizontal tabs: an underline directly below the active label. Active navigation must remain distinguishable without relying on color alone.

## 3. Shared interaction patterns

- Use shared `Button`, `IconButton`, `Card`, `Badge`, `Pill`, `PillGroup`, `Tabs`, `PageHeader`, `Loading`, `ErrorState`, and `EmptyState` components where applicable.
- Keep hover and focus states consistent and preserve visible keyboard focus.
- Render severity, event status, webhook delivery status, and early-warning status with explicit text labels as well as color.
- Use clear loading, empty, retryable error, and stale-data states. Do not present failed or unavailable AI output as a completed report.
- Keep long identifiers and messages readable through wrapping, truncation with accessible titles, or horizontal scrolling where appropriate.

## 4. Data presentation boundaries

The live operator views are `Events`, `Alerts`, and `Reports`:

- **Events:** show event severity and triage state, support filters and pagination, and make the result of a `409 Conflict` explicit. After a conflict, display the refreshed backend state rather than a speculative local update.
- **Alerts:** distinguish `PENDING`, `SENT`, and `FAILED` delivery states and expose retry/attempt information when available.
- **Reports:** visually separate deterministic backend evidence (machine, timestamps, baseline, threshold, window counts, rule version, and source event IDs) from AI-generated summaries, hypotheses, recommended checks, and data limitations. Make report versions selectable.

The Dashboard and `/ai/*` Analysis screens still contain local demo data. Do not style or describe them as live telemetry views. The backend `POST /api/chat` endpoint is not currently connected to the `/ai/assistant` mock screen.

## 5. Accessibility and consistency

- Use semantic buttons and links for actions and navigation.
- Provide accessible names for icon-only controls and labels for form fields.
- Keep status information available as text, not color alone.
- Preserve adequate text/background contrast in both themes.
- Respect reduced-motion preferences when adding transitions.
- Keep table and card layouts usable at desktop, tablet, and mobile widths.
