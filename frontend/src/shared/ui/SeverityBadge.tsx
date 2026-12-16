import { Badge } from './Badge';
import { metaFor, severityMeta } from './status-meta';

export function SeverityBadge({ severity }: { severity: string }) {
  const { label, tone } = metaFor(severityMeta, severity);
  return <Badge tone={tone}>{label}</Badge>;
}
