import { formatTimestamp } from '@/shared/lib/format';
import { Card } from '@/shared/ui/Card';
import { CardTitle } from '@/shared/ui/CardTitle';
import { windowRange } from '../format';
import type { EarlyWarningDto } from '../types';

function Marker({ value, max, className }: { value: number; max: number; className: string }) {
  return (
    <div
      aria-hidden="true"
      style={{ bottom: `${(value / max) * 100}%` }}
      className={`pointer-events-none absolute inset-x-0 border-t-2 border-dashed ${className}`}
    />
  );
}

function WindowChart({ episode }: { episode: EarlyWarningDto }) {
  const { windows, threshold, baselineWarnAverage } = episode;
  if (windows.length === 0) {
    return <p className="mt-4 text-sm text-muted">No window measurements recorded.</p>;
  }

  const max = Math.max(
    1,
    threshold ?? 0,
    baselineWarnAverage ?? 0,
    ...windows.map((w) => w.warnCount),
  );
  const peak = Math.max(...windows.map((w) => w.warnCount));
  const summary = `WARN count per ${episode.windowSeconds} s window, ${windows.length} windows, peak ${peak}${
    threshold !== null ? `, threshold ${threshold}` : ''
  }${baselineWarnAverage !== null ? `, baseline ${baselineWarnAverage}` : ''}`;

  return (
    <>
      <div
        role="img"
        aria-label={summary}
        className="relative mt-5 flex h-[180px] items-end gap-1 border-b border-border"
      >
        {windows.map((window) => {
          const above = threshold !== null && window.warnCount > threshold;
          return (
            <div
              key={window.windowStart}
              title={`${windowRange(window)} · ${window.warnCount} WARN`}
              style={{ height: `${(window.warnCount / max) * 100}%` }}
              className={`min-h-px min-w-1 flex-1 rounded-t-[3px] opacity-85 transition-opacity duration-150 hover:opacity-100 ${
                above ? 'bg-danger' : 'bg-accent'
              }`}
            />
          );
        })}
        {threshold !== null && <Marker value={threshold} max={max} className="border-danger" />}
        {baselineWarnAverage !== null && (
          <Marker value={baselineWarnAverage} max={max} className="border-muted" />
        )}
      </div>
      <div className="mt-2 flex justify-between gap-3 text-xs text-muted">
        <span>{new Date(windows[0].windowStart).toLocaleTimeString()}</span>
        <span>{new Date(windows[windows.length - 1].windowEnd).toLocaleTimeString()}</span>
      </div>
      <ul className="mt-3 flex flex-wrap gap-x-5 gap-y-1 text-[13px] text-muted">
        <li className="flex items-center gap-2">
          <span aria-hidden="true" className="size-2.5 rounded-sm bg-accent" />
          WARN count
        </li>
        <li className="flex items-center gap-2">
          <span aria-hidden="true" className="size-2.5 rounded-sm bg-danger" />
          Above threshold
        </li>
        {threshold !== null && (
          <li className="flex items-center gap-2">
            <span aria-hidden="true" className="w-4 border-t-2 border-dashed border-danger" />
            Threshold ({threshold})
          </li>
        )}
        {baselineWarnAverage !== null && (
          <li className="flex items-center gap-2">
            <span aria-hidden="true" className="w-4 border-t-2 border-dashed border-muted" />
            Baseline average ({baselineWarnAverage})
          </li>
        )}
      </ul>
    </>
  );
}

export function EpisodeTimeline({ episode }: { episode: EarlyWarningDto }) {
  const moments = [
    { label: 'Started', value: formatTimestamp(episode.startedAt) },
    { label: 'Detected', value: formatTimestamp(episode.detectedAt) },
    { label: 'Last updated', value: formatTimestamp(episode.lastUpdatedAt) },
    { label: 'Ended', value: episode.endedAt ? formatTimestamp(episode.endedAt) : 'Ongoing' },
  ];

  return (
    <Card>
      <CardTitle>Timeline</CardTitle>
      <dl className="mt-3 grid grid-cols-2 gap-3 md:grid-cols-4">
        {moments.map((moment) => (
          <div key={moment.label}>
            <dt className="text-sm text-muted">{moment.label}</dt>
            <dd className="text-[15px]">{moment.value}</dd>
          </div>
        ))}
      </dl>
      <WindowChart episode={episode} />
    </Card>
  );
}
