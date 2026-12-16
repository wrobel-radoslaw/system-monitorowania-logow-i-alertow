import { useEffect } from 'react';
import { useSearchParams } from 'react-router';
import { usePolling } from '@/shared/lib/usePolling';
import { Button } from '@/shared/ui/Button';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Loading } from '@/shared/ui/Loading';
import { PageHeader } from '@/shared/ui/PageHeader';
import { Pagination } from '@/shared/ui/Pagination';
import { Pill } from '@/shared/ui/Pill';
import { PillGroup } from '@/shared/ui/PillGroup';
import { episodeStatusMeta } from '@/shared/ui/status-meta';
import { EpisodeTable } from '../components/EpisodeTable';
import {
  EPISODES_PAGE_SIZE,
  filterEpisodes,
  readEpisodeFilters,
  readPage,
  type EpisodeFilters,
} from '../filters';
import { useEpisodes, useReportHistories } from '../hooks/useEarlyWarnings';

const statusOptions = [
  { value: '', label: 'All' },
  ...Object.entries(episodeStatusMeta).map(([value, meta]) => ({ value, label: meta.label })),
];

export function EpisodesPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const filters = readEpisodeFilters(searchParams);
  const page = readPage(searchParams);
  const { data, error, isPending, isFetching, refetch } = useEpisodes();

  const filtered = filterEpisodes(data ?? [], filters);
  const totalPages = Math.ceil(filtered.length / EPISODES_PAGE_SIZE);
  const pageItems = filtered.slice((page - 1) * EPISODES_PAGE_SIZE, page * EPISODES_PAGE_SIZE);
  const machines = [
    ...new Set([...(data ?? []).map((episode) => episode.machineId), filters.machineId]),
  ]
    .filter(Boolean)
    .sort();

  const historyQueries = useReportHistories(pageItems.map((episode) => episode.episodeId));
  const histories = new Map(
    pageItems.map((episode, index) => [episode.episodeId, historyQueries[index]]),
  );
  const historiesFetching = historyQueries.some((query) => query.isFetching);

  usePolling(
    () =>
      Promise.all([
        refetch({ cancelRefetch: false }),
        ...historyQueries.map((query) => query.refetch({ cancelRefetch: false })),
      ]),
    { paused: isFetching || historiesFetching },
  );

  useEffect(() => {
    if (totalPages > 0 && page > totalPages) {
      setSearchParams(
        (current) => {
          const next = new URLSearchParams(current);
          next.set('page', String(totalPages));
          return next;
        },
        { replace: true },
      );
    }
  }, [page, totalPages, setSearchParams]);

  function changeFilter(name: keyof EpisodeFilters, value: string) {
    const next = new URLSearchParams(searchParams);
    if (value) next.set(name, value);
    else next.delete(name);
    next.delete('page');
    setSearchParams(next, { replace: true });
  }

  function clearFilters() {
    setSearchParams({}, { replace: true });
  }

  function changePage(nextPage: number) {
    const next = new URLSearchParams(searchParams);
    next.set('page', String(nextPage));
    setSearchParams(next);
  }

  function renderResults() {
    if (error && !data) {
      return <ErrorState error={error} onRetry={() => void refetch()} retrying={isFetching} />;
    }
    if (isPending) return <Loading />;
    if (data.length === 0) {
      return (
        <EmptyState
          message="No early warnings detected yet"
          hint="Episodes appear here when a machine shows a sustained rise in WARN events."
        />
      );
    }
    if (filtered.length === 0) {
      return (
        <EmptyState
          message="No episodes match these filters"
          action={<Button onClick={clearFilters}>Clear filters</Button>}
        />
      );
    }
    return (
      <>
        <EpisodeTable episodes={pageItems} histories={histories} />
        <Pagination
          page={Math.min(page, totalPages)}
          totalPages={totalPages}
          shownCount={pageItems.length}
          totalCount={filtered.length}
          onPageChange={changePage}
        />
      </>
    );
  }

  return (
    <>
      <PageHeader title="Reports" subtitle="Early-warning episodes and their AI reports" />
      <div className="flex flex-col gap-5">
        <div className="flex flex-wrap items-end gap-3">
          <PillGroup label="Status">
            {statusOptions.map((option) => (
              <Pill
                key={option.label}
                active={filters.status === option.value}
                onClick={() => changeFilter('status', option.value)}
              >
                {option.label}
              </Pill>
            ))}
          </PillGroup>
          <label className="flex flex-col gap-1 text-sm text-muted">
            Machine
            <select
              value={filters.machineId}
              onChange={(event) => changeFilter('machineId', event.target.value)}
              className="h-11 rounded-lg border border-border bg-bg px-3 text-[15px] text-text"
            >
              <option value="">All machines</option>
              {machines.map((machine) => (
                <option key={machine} value={machine}>
                  {machine}
                </option>
              ))}
            </select>
          </label>
        </div>
        {error && data && (
          <ErrorState error={error} onRetry={() => void refetch()} retrying={isFetching} />
        )}
        {renderResults()}
      </div>
    </>
  );
}
