import { Badge, type BadgeTone } from './Badge';

const statusTone: Record<string, BadgeTone> = {
  NEW: 'warn',
  ACKNOWLEDGED: 'info',
  RESOLVED: 'success',
};

const statusLabel: Record<string, string> = {
  NEW: 'New',
  ACKNOWLEDGED: 'Acknowledged',
  RESOLVED: 'Resolved',
};

export function EventStatusBadge({ status }: { status: string }) {
  return <Badge tone={statusTone[status] ?? 'neutral'}>{statusLabel[status] ?? status}</Badge>;
}
