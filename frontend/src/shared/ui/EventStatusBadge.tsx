import { Badge } from './Badge';
import { eventStatusMeta, metaFor } from './status-meta';

export function EventStatusBadge({ status }: { status: string }) {
  const { label, tone } = metaFor(eventStatusMeta, status);
  return <Badge tone={tone}>{label}</Badge>;
}
