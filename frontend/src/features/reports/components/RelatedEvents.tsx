import { Link } from 'react-router';
import { Card } from '@/shared/ui/Card';
import { CardTitle } from '@/shared/ui/CardTitle';
import type { EarlyWarningDto, EarlyWarningWindowDto } from '../types';
import { eventPath, windowRange } from '../format';

const COLLAPSE_AFTER = 5;

function EventLinks({ eventIds }: { eventIds: string[] }) {
  if (eventIds.length === 0) return <span className="text-sm text-muted">No events</span>;
  return (
    <ul className="flex flex-wrap gap-x-3 gap-y-1">
      {eventIds.map((eventId) => (
        <li key={eventId} className="min-w-0">
          <Link
            to={eventPath(eventId)}
            title={eventId}
            className="block max-w-[260px] truncate font-mono text-[13px] text-accent hover:underline"
          >
            {eventId}
          </Link>
        </li>
      ))}
    </ul>
  );
}

function WindowList({ windows }: { windows: EarlyWarningWindowDto[] }) {
  return (
    <ul className="flex flex-col gap-2">
      {windows.map((window) => (
        <li
          key={window.windowStart}
          className="flex flex-col gap-1 border-t border-border pt-2 sm:flex-row sm:gap-4"
        >
          <span className="shrink-0 text-[13px] text-muted sm:w-[210px]">
            {windowRange(window)} · {window.warnCount} WARN
          </span>
          <EventLinks eventIds={window.eventIds} />
        </li>
      ))}
    </ul>
  );
}

export function RelatedEvents({ episode }: { episode: EarlyWarningDto }) {
  const windowFor = new Map<string, EarlyWarningWindowDto>();
  for (const window of episode.windows) {
    for (const eventId of window.eventIds) windowFor.set(eventId, window);
  }
  const windowsWithEvents = episode.windows.filter((window) => window.eventIds.length > 0);

  return (
    <Card>
      <CardTitle>Related events</CardTitle>
      <h3 className="mt-4 mb-2 text-sm font-semibold">Source events</h3>
      {episode.sourceEventIds.length === 0 ? (
        <p className="text-sm text-muted">No source events recorded.</p>
      ) : (
        <ul className="flex flex-col gap-1.5">
          {episode.sourceEventIds.map((eventId) => {
            const window = windowFor.get(eventId);
            return (
              <li key={eventId} className="flex flex-col gap-x-4 sm:flex-row sm:items-baseline">
                <Link
                  to={eventPath(eventId)}
                  title={eventId}
                  className="min-w-0 truncate font-mono text-[13px] text-accent hover:underline sm:w-[320px]"
                >
                  {eventId}
                </Link>
                <span className="text-[13px] text-muted">
                  {window ? windowRange(window) : 'Time not recorded'}
                </span>
              </li>
            );
          })}
        </ul>
      )}

      <h3 className="mt-5 mb-2 text-sm font-semibold">Events per window</h3>
      {windowsWithEvents.length === 0 ? (
        <p className="text-sm text-muted">No events recorded per window.</p>
      ) : windowsWithEvents.length > COLLAPSE_AFTER ? (
        <details>
          <summary className="cursor-pointer text-sm text-muted">
            Show {windowsWithEvents.length} windows
          </summary>
          <div className="mt-2">
            <WindowList windows={windowsWithEvents} />
          </div>
        </details>
      ) : (
        <WindowList windows={windowsWithEvents} />
      )}
    </Card>
  );
}
