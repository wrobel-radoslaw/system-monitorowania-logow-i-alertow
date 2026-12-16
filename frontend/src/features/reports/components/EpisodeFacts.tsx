import type { ReactNode } from 'react';
import { Card } from '@/shared/ui/Card';
import { CardTitle } from '@/shared/ui/CardTitle';
import type { EarlyWarningDto } from '../types';

function formatNumber(value: number | null, insufficient: boolean) {
  if (value === null) return insufficient ? '— (insufficient data)' : '—';
  return Number.isInteger(value) ? String(value) : value.toFixed(2);
}

export function SectionLabel({ children }: { children: ReactNode }) {
  return <p className="text-xs font-semibold tracking-[.06em] text-muted uppercase">{children}</p>;
}

export function EpisodeFacts({ episode }: { episode: EarlyWarningDto }) {
  const insufficient = episode.status === 'INSUFFICIENT_DATA';
  const mono = 'font-mono text-[13px]';
  const fields = [
    {
      label: 'Baseline WARN average',
      value: formatNumber(episode.baselineWarnAverage, insufficient),
    },
    { label: 'Current WARN count', value: episode.currentWarnCount },
    { label: 'Threshold', value: formatNumber(episode.threshold, insufficient) },
    { label: 'Window length', value: `${episode.windowSeconds} s` },
    { label: 'Baseline windows', value: episode.baselineWindowCount },
    { label: 'Required consecutive windows', value: episode.requiredConsecutiveWindows },
    { label: 'Rule version', value: <span className={mono}>{episode.ruleVersion}</span> },
    { label: 'Warning reason', value: episode.warningReason || '—' },
  ];

  return (
    <Card>
      <div className="mb-3 flex flex-wrap items-baseline justify-between gap-2">
        <CardTitle>Facts</CardTitle>
        <SectionLabel>Computed by backend</SectionLabel>
      </div>
      <dl className="grid grid-cols-1 items-baseline gap-x-8 gap-y-1 sm:grid-cols-[max-content_1fr] sm:gap-y-3">
        {fields.map((field) => (
          <div key={field.label} className="contents">
            <dt className="mt-3 text-sm text-muted first:mt-0 sm:mt-0">{field.label}</dt>
            <dd className="break-words">{field.value}</dd>
          </div>
        ))}
      </dl>
    </Card>
  );
}
