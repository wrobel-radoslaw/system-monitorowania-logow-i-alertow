import { Badge } from '@/shared/ui/Badge';
import { episodeStatusMeta, metaFor, reportStatusMeta } from '@/shared/ui/status-meta';

export function EpisodeStatusBadge({ status }: { status: string }) {
  const { label, tone } = metaFor(episodeStatusMeta, status);
  return <Badge tone={tone}>{label}</Badge>;
}

export function ReportStatusBadge({ status }: { status: string }) {
  const { label, tone } = metaFor(reportStatusMeta, status);
  return <Badge tone={tone}>{label}</Badge>;
}
