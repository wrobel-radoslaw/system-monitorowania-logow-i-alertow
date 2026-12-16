import { useQueries, useQuery } from '@tanstack/react-query';
import { earlyWarningKeys } from '../api/early-warning-keys';
import { getEpisode, getEpisodes, getReport, getReports } from '../api/early-warnings-api';

export function useEpisodes() {
  return useQuery({
    queryKey: earlyWarningKeys.list(),
    queryFn: ({ signal }) => getEpisodes(signal),
  });
}

export function useEpisode(episodeId: string) {
  return useQuery({
    queryKey: earlyWarningKeys.detail(episodeId),
    queryFn: ({ signal }) => getEpisode(episodeId, signal),
    enabled: episodeId !== '',
  });
}

export function useReports(episodeId: string) {
  return useQuery({
    queryKey: earlyWarningKeys.reports(episodeId),
    queryFn: ({ signal }) => getReports(episodeId, signal),
    enabled: episodeId !== '',
  });
}

export function useReportHistories(episodeIds: string[]) {
  return useQueries({
    queries: episodeIds.map((episodeId) => ({
      queryKey: earlyWarningKeys.reports(episodeId),
      queryFn: ({ signal }: { signal: AbortSignal }) => getReports(episodeId, signal),
    })),
  });
}

export function useReport(episodeId: string, version: number | undefined) {
  return useQuery({
    queryKey: earlyWarningKeys.report(episodeId, version ?? 0),
    queryFn: ({ signal }) => getReport(episodeId, version ?? 0, signal),
    enabled: episodeId !== '' && version !== undefined,
  });
}
