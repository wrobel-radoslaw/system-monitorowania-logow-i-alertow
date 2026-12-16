import type { UseQueryResult } from '@tanstack/react-query';
import { Link, useLocation, useNavigate } from 'react-router';
import { formatTimestamp } from '@/shared/lib/format';
import { useDevice } from '@/shared/lib/useDevice';
import { Spinner } from '@/shared/ui/Spinner';
import { Table, TableRow, tableCell } from '@/shared/ui/Table';
import { episodePath } from '../filters';
import type { EarlyWarningDto, EarlyWarningReportDto } from '../types';
import { EpisodeStatusBadge, ReportStatusBadge } from './StatusBadges';

type ReportHistory = UseQueryResult<EarlyWarningReportDto[]>;

const cell = `${tableCell} py-[11px]`;
const monoCell = `${cell} truncate font-mono text-[13px]`;

function latestReport(reports: EarlyWarningReportDto[] | undefined) {
  if (!reports || reports.length === 0) return undefined;
  return reports.reduce((latest, report) => (report.version > latest.version ? report : latest));
}

function ReportCell({ history }: { history: ReportHistory | undefined }) {
  if (!history || history.isPending) {
    return <Spinner aria-label="Loading report" />;
  }
  if (history.isError && !history.data) {
    return (
      <span className="text-muted" title="Couldn't load report">
        —
      </span>
    );
  }
  const latest = latestReport(history.data);
  if (!latest) return <span className="text-sm text-muted">No report yet</span>;
  return (
    <span className="flex items-center gap-2">
      <span className="font-mono text-[13px]">v{latest.version}</span>
      <ReportStatusBadge status={latest.status} />
    </span>
  );
}

type EpisodeTableProps = {
  episodes: EarlyWarningDto[];
  histories: Map<string, ReportHistory>;
};

function EpisodeCards({ episodes, histories, search }: EpisodeTableProps & { search: string }) {
  return (
    <ul className="flex flex-col gap-2.5">
      {episodes.map((episode) => (
        <li key={episode.episodeId}>
          <Link
            to={episodePath(episode.episodeId, search)}
            className="flex min-w-0 flex-col gap-1.5 rounded-xl border border-border bg-surface p-4 transition-colors duration-150 hover:border-muted"
          >
            <span className="flex flex-wrap items-center justify-between gap-2">
              <span className="flex items-center gap-2">
                <EpisodeStatusBadge status={episode.status} />
                <ReportCell history={histories.get(episode.episodeId)} />
              </span>
              <span className="text-[13px] text-muted">
                {formatTimestamp(episode.lastUpdatedAt)}
              </span>
            </span>
            <span className="font-mono text-[13px] font-semibold">{episode.machineId}</span>
            <span className="truncate font-mono text-xs text-muted">{episode.episodeId}</span>
          </Link>
        </li>
      ))}
    </ul>
  );
}

export function EpisodeTable({ episodes, histories }: EpisodeTableProps) {
  const device = useDevice();
  const navigate = useNavigate();
  const search = useLocation().search;
  if (device === 'mobile') {
    return <EpisodeCards episodes={episodes} histories={histories} search={search} />;
  }

  const showStarted = device === 'desktop';
  const headers = [
    'Episode',
    'Machine',
    'Status',
    ...(showStarted ? ['Started'] : []),
    'Last updated',
    'Report',
  ];

  return (
    <Table
      headers={headers}
      minWidth={showStarted ? 'min-w-[860px]' : 'min-w-[680px]'}
      className="table-fixed"
      columns={
        <colgroup>
          <col />
          <col className="w-[110px]" />
          <col className="w-[140px]" />
          {showStarted && <col className="w-[170px]" />}
          <col className="w-[160px]" />
          <col className="w-[170px]" />
        </colgroup>
      }
    >
      {episodes.map((episode) => (
        <TableRow
          key={episode.episodeId}
          onClick={() => navigate(episodePath(episode.episodeId, search))}
          className="cursor-pointer"
        >
          <td className={monoCell}>
            <Link
              to={episodePath(episode.episodeId, search)}
              onClick={(clickEvent) => clickEvent.stopPropagation()}
              title={episode.episodeId}
              className="block truncate hover:underline"
            >
              {episode.episodeId}
            </Link>
          </td>
          <td title={episode.machineId} className={monoCell}>
            {episode.machineId}
          </td>
          <td className={cell}>
            <EpisodeStatusBadge status={episode.status} />
          </td>
          {showStarted && (
            <td className={`${cell} truncate text-[13px] text-muted`}>
              {formatTimestamp(episode.startedAt)}
            </td>
          )}
          <td className={`${cell} truncate text-[13px] text-muted`}>
            {formatTimestamp(episode.lastUpdatedAt)}
          </td>
          <td className={cell}>
            <ReportCell history={histories.get(episode.episodeId)} />
          </td>
        </TableRow>
      ))}
    </Table>
  );
}
