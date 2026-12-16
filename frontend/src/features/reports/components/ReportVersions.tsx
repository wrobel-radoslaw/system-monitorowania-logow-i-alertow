import { formatTimestamp } from '@/shared/lib/format';
import { Badge } from '@/shared/ui/Badge';
import type { EarlyWarningReportDto } from '../types';
import { ReportStatusBadge } from './StatusBadges';

type ReportVersionsProps = {
  reports: EarlyWarningReportDto[];
  selected: number;
  latest: number;
  onSelect: (version: number) => void;
};

export function ReportVersions({ reports, selected, latest, onSelect }: ReportVersionsProps) {
  const newestFirst = [...reports].sort((a, b) => b.version - a.version);

  return (
    <nav aria-label="Report versions" className="print:hidden">
      <ul className="flex flex-col gap-1">
        {newestFirst.map((report) => {
          const active = report.version === selected;
          return (
            <li key={report.version}>
              <button
                type="button"
                aria-current={active ? 'true' : undefined}
                onClick={() => onSelect(report.version)}
                className={`flex w-full flex-wrap items-center gap-2 rounded-lg border px-3 py-2 text-left transition-colors duration-150 hover:bg-hover ${
                  active ? 'border-accent' : 'border-transparent'
                }`}
              >
                <span className="font-mono text-sm font-semibold">v{report.version}</span>
                {report.version === latest && <Badge tone="success">Latest</Badge>}
                <ReportStatusBadge status={report.status} />
                <span className="w-full text-xs text-muted">
                  {formatTimestamp(report.createdAt)}
                </span>
              </button>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}
