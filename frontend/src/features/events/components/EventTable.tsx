import { Link, useLocation, useNavigate } from 'react-router';
import { formatTime, formatTimestamp } from '@/shared/lib/format';
import { useDevice } from '@/shared/lib/useDevice';
import { detailsPath } from '../details-link';
import type { EventDto } from '../types';
import { Table, TableRow, tableCell } from '@/shared/ui/Table';
import { SeverityBadge } from '@/shared/ui/SeverityBadge';
import { EventStatusBadge } from '@/shared/ui/EventStatusBadge';

const cell = `${tableCell} py-[11px]`;
const monoCell = `${cell} truncate font-mono text-[13px]`;

function EventCards({ events, search }: { events: EventDto[]; search: string }) {
  return (
    <ul className="flex flex-col gap-2.5">
      {events.map((event) => (
        <li key={event.eventId}>
          <Link
            to={detailsPath(event.eventId, search)}
            className="flex min-w-0 flex-col gap-1.5 rounded-xl border border-border bg-surface p-4 transition-colors duration-150 hover:border-muted"
          >
            <span className="flex items-center justify-between gap-2">
              <span className="flex items-center gap-2">
                <SeverityBadge severity={event.severity} />
                <EventStatusBadge status={event.status} />
              </span>
              <span
                title={formatTimestamp(event.timestamp)}
                className="font-mono text-[13px] text-muted"
              >
                {formatTime(event.timestamp)}
              </span>
            </span>
            <span className="flex min-w-0 items-baseline gap-2 font-mono text-[13px]">
              <span className="shrink-0 font-semibold">{event.machineId}</span>
              <span className="truncate text-muted" title={event.code}>
                {event.code}
              </span>
            </span>
            <span className="font-mono text-[13px] leading-normal break-words">
              {event.message}
            </span>
            <span className="truncate font-mono text-xs text-muted" title={event.eventId}>
              {event.eventId}
            </span>
          </Link>
        </li>
      ))}
    </ul>
  );
}

export function EventTable({ events }: { events: EventDto[] }) {
  const device = useDevice();
  const navigate = useNavigate();
  const search = useLocation().search;
  if (device === 'mobile') return <EventCards events={events} search={search} />;

  const showCode = device === 'desktop';
  const headers = ['Time', 'Machine', 'Level', ...(showCode ? ['Code'] : []), 'Status', 'Message'];

  return (
    <Table
      headers={headers}
      minWidth={showCode ? 'min-w-[860px]' : 'min-w-[630px]'}
      className="table-fixed"
      columns={
        <colgroup>
          <col className={showCode ? 'w-[140px]' : 'w-[130px]'} />
          <col className={showCode ? 'w-[130px]' : 'w-[120px]'} />
          <col className="w-[100px]" />
          {showCode && <col className="w-[160px]" />}
          <col className="w-[136px]" />
          <col />
        </colgroup>
      }
    >
      {events.map((event) => (
        <TableRow
          key={event.eventId}
          onClick={() => navigate(detailsPath(event.eventId, search))}
          className="cursor-pointer"
        >
          <td
            title={formatTimestamp(event.timestamp)}
            className={`${cell} truncate font-mono text-[13px] text-muted`}
          >
            {formatTime(event.timestamp)}
          </td>
          <td title={event.machineId} className={monoCell}>
            {event.machineId}
          </td>
          <td className={cell}>
            <SeverityBadge severity={event.severity} />
          </td>
          {showCode && (
            <td title={event.code} className={monoCell}>
              {event.code}
            </td>
          )}
          <td className={cell}>
            <EventStatusBadge status={event.status} />
          </td>
          <td className={`${cell} font-mono text-[13px]`}>
            <Link
              to={detailsPath(event.eventId, search)}
              onClick={(clickEvent) => clickEvent.stopPropagation()}
              title={`${event.message} (${event.eventId})`}
              className="block truncate hover:underline"
            >
              {event.message}
            </Link>
          </td>
        </TableRow>
      ))}
    </Table>
  );
}
