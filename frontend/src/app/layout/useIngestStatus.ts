import { useQuery } from '@tanstack/react-query';
import { apiFetch } from '@/shared/lib/api-client';
import { MACHINE_IDS } from '@/features/events';
import type { StatusTone } from './StatusDot';

const HEALTH_REFRESH_MS = 30_000;

type IngestStatus = { text: string; short: string; tone: StatusTone };

export function useIngestStatus(): IngestStatus {
  const { isPending, isError } = useQuery({
    queryKey: ['health'],
    queryFn: ({ signal }) => apiFetch('/api/health', { signal }),
    refetchInterval: HEALTH_REFRESH_MS,
  });

  if (isPending) return { text: 'Checking API...', short: 'Checking', tone: 'pending' };
  if (isError) return { text: 'API unavailable', short: 'Offline', tone: 'error' };
  return { text: `Ingest live · ${MACHINE_IDS.length} sources`, short: 'Live', tone: 'ok' };
}
