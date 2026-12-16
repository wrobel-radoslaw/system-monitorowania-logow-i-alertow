import { formatTimestamp } from '@/shared/lib/format';
import { useDevice } from '@/shared/lib/useDevice';
import { SeverityBadge } from '@/shared/ui/SeverityBadge';
import { Table, TableRow, tableCell } from '@/shared/ui/Table';
import type { AlertDto } from '../types';
import { DeliveryStatusBadge } from './DeliveryStatusBadge';

const headers = ['Triggered', 'Event', 'Machine', 'Severity', 'Rule', 'Delivery'];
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

  return (
    <Table
      headers={headers}
      minWidth="min-w-[900px]"
      className="table-fixed"
      columns={
        <colgroup>
          <col className="w-[190px]" />
          <col />
          <col className="w-[140px]" />
          <col className="w-[110px]" />
          <col className="w-[150px]" />
          <col className="w-[120px]" />
        </colgroup>
      }
    >
      {alerts.map((alert) => (
        <TableRow key={alert.alertId}>
          <td className={`${cell} text-[13px] text-muted`}>{formatTimestamp(alert.triggeredAt)}</td>
          <td title={alert.eventId} className={monoCell}>
            {alert.eventId}
          </td>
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
