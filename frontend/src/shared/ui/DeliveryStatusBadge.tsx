import { CircleHelp } from 'lucide-react';
import { Badge } from './Badge';
import { deliveryStatusMeta, metaFor } from './status-meta';

export function DeliveryStatusBadge({ status }: { status: string }) {
  const { label, tone, Icon = CircleHelp } = metaFor(deliveryStatusMeta, status);
  return (
    <Badge tone={tone} icon={Icon}>
      {label}
    </Badge>
  );
}
