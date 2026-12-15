import { Badge, type BadgeTone } from './Badge';

const severityTone: Record<string, BadgeTone> = {
  INFO: 'info',
  WARN: 'warn',
  ERROR: 'danger',
  CRITICAL: 'critical',
};

export function SeverityBadge({ severity }: { severity: string }) {
  return <Badge tone={severityTone[severity] ?? 'neutral'}>{severity}</Badge>;
}
