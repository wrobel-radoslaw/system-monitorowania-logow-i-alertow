import { apiFetch } from '@/shared/lib/api-client';
import type { EarlyWarningDto, EarlyWarningReportDto } from '../types';

const BASE = '/api/early-warnings';

function episodePath(episodeId: string) {
  return `${BASE}/${encodeURIComponent(episodeId)}`;
}

export function getEpisodes(signal?: AbortSignal) {
  return apiFetch<EarlyWarningDto[]>(BASE, { signal });
}

export function getEpisode(episodeId: string, signal?: AbortSignal) {
  return apiFetch<EarlyWarningDto>(episodePath(episodeId), { signal });
}

export function getReports(episodeId: string, signal?: AbortSignal) {
  return apiFetch<EarlyWarningReportDto[]>(`${episodePath(episodeId)}/reports`, { signal });
}

export function getReport(episodeId: string, version: number, signal?: AbortSignal) {
  return apiFetch<EarlyWarningReportDto>(`${episodePath(episodeId)}/reports/${version}`, {
    signal,
  });
}
