import { CircleCheck, CircleHelp, CircleX, Clock, type LucideIcon } from 'lucide-react';
import type { DeliveryStatus } from '../types';

type StatusStyle = { label: string; className: string; Icon: LucideIcon };

const deliveryStatusStyle: Record<DeliveryStatus, StatusStyle> = {
  PENDING: { label: 'Pending', className: 'text-warn', Icon: Clock },
  SENT: { label: 'Sent', className: 'text-success', Icon: CircleCheck },
  FAILED: { label: 'Failed', className: 'text-danger', Icon: CircleX },
};

function styleFor(status: string): StatusStyle {
  return (
    deliveryStatusStyle[status as DeliveryStatus] ?? {
      label: status || 'Unknown',
      className: 'text-muted',
      Icon: CircleHelp,
    }
  );
}

export function DeliveryStatusBadge({ status }: { status: string }) {
  const { label, className, Icon } = styleFor(status);
  return (
    <span
      className={`inline-flex items-center gap-1 rounded-full border border-current px-2 py-0.5 text-xs font-semibold whitespace-nowrap ${className}`}
    >
      <Icon aria-hidden="true" className="size-3.5 shrink-0" />
      {label}
    </span>
  );
}
