import { EPISODE_STATUSES, type EarlyWarningDto } from './types';

export const EPISODES_PAGE_SIZE = 10;
export const REPORTS_PATH = '/reports';

export type EpisodeFilters = { status: string; machineId: string };

export function readEpisodeFilters(params: URLSearchParams): EpisodeFilters {
  const status = params.get('status') ?? '';
  return {
    status: (EPISODE_STATUSES as readonly string[]).includes(status) ? status : '',
    machineId: params.get('machineId') ?? '',
  };
}

export function readPage(params: URLSearchParams) {
  const page = Number(params.get('page'));
  return Number.isInteger(page) && page >= 1 ? page : 1;
}

export function filterEpisodes(episodes: EarlyWarningDto[], filters: EpisodeFilters) {
  return episodes
    .filter(
      (episode) =>
        (!filters.status || episode.status === filters.status) &&
        (!filters.machineId || episode.machineId === filters.machineId),
    )
    .sort((a, b) => Date.parse(b.lastUpdatedAt) - Date.parse(a.lastUpdatedAt));
}

export function episodePath(episodeId: string, search = '') {
  return `${REPORTS_PATH}/${encodeURIComponent(episodeId)}${search}`;
}
