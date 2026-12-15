import { apiFetch } from '@/shared/lib/api-client';
import type { AlertDto } from '../types';

export function getAlerts(signal?: AbortSignal) {
  return apiFetch<AlertDto[]>('/api/alerts', { signal });
}
