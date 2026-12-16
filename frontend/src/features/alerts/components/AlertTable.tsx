import { formatTimestamp } from '@/shared/lib/format';
import { useDevice } from '@/shared/lib/useDevice';
import { DeliveryStatusBadge } from '@/shared/ui/DeliveryStatusBadge';
import { SeverityBadge } from '@/shared/ui/SeverityBadge';
import { Table, TableRow, tableCell } from '@/shared/ui/Table';
import type { AlertDto } from '../types';

const cell = `${tableCell} py-[11px]`;
const monoCell = `${cell} truncate font-mono text-[13px]`;

function AlertCards({ alerts }: { alerts: AlertDto[] }) {
  return (
    <ul className="flex flex-col gap-2.5">
      {alerts.map((alert) => (
        <li
          key={alert.alertId}
          className="flex min-w-0 flex-col gap-1.5 rounded-xl border border-border bg-surface p-4"
        >
          <span className="flex flex-wrap items-center justify-between gap-2">
            <span className="flex items-center gap-2">
              <SeverityBadge severity={alert.severity} />
              <DeliveryStatusBadge status={alert.deliveryStatus} />
            </span>
            <span className="text-[13px] text-muted">{formatTimestamp(alert.triggeredAt)}</span>
          </span>
          <span className="flex min-w-0 items-baseline gap-2 font-mono text-[13px]">
            <span className="shrink-0 font-semibold">{alert.machineId}</span>
            <span className="truncate text-muted">{alert.ruleName}</span>
          </span>
          <span className="truncate font-mono text-xs text-muted">{alert.eventId}</span>
        </li>
      ))}
    </ul>
  );
}

export function AlertTable({ alerts }: { alerts: AlertDto[] }) {
  const device = useDevice();
  if (device === 'mobile') return <AlertCards alerts={alerts} />;

  const showEvent = device === 'desktop';
  const headers = [
    'Triggered',
    ...(showEvent ? ['Event'] : []),
    'Machine',
    'Severity',
    'Rule',
    'Delivery',
  ];

  return (
    <Table
      headers={headers}
      minWidth={showEvent ? 'min-w-[860px]' : 'min-w-[620px]'}
      className="table-fixed"
      columns={
        <colgroup>
          <col className="w-[190px]" />
          {showEvent && <col />}
          <col className="w-[130px]" />
          <col className="w-[100px]" />
          <col className={showEvent ? 'w-[150px]' : undefined} />
          <col className="w-[120px]" />
        </colgroup>
      }
    >
      {alerts.map((alert) => (
        <TableRow key={alert.alertId}>
          <td
            title={formatTimestamp(alert.triggeredAt)}
            className={`${cell} truncate text-[13px] text-muted`}
          >
            {formatTimestamp(alert.triggeredAt)}
          </td>
          {showEvent && (
            <td title={alert.eventId} className={monoCell}>
              {alert.eventId}
            </td>
          )}
          <td title={alert.machineId} className={monoCell}>
            {alert.machineId}
          </td>
          <td className={cell}>
            <SeverityBadge severity={alert.severity} />
          </td>
          <td title={alert.ruleName} className={monoCell}>
            {alert.ruleName}
          </td>
          <td className={cell}>
            <DeliveryStatusBadge status={alert.deliveryStatus} />
          </td>
        </TableRow>
      ))}
    </Table>
  );
}
