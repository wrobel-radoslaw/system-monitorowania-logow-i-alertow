import { useEffect, useState } from 'react';
import { useIsMutating } from '@tanstack/react-query';
import { useSearchParams } from 'react-router';
import { usePolling } from '@/shared/lib/usePolling';
import { Button } from '@/shared/ui/Button';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Loading } from '@/shared/ui/Loading';
import { PageHeader } from '@/shared/ui/PageHeader';
import { Pill } from '@/shared/ui/Pill';
import { PillGroup } from '@/shared/ui/PillGroup';
import { severityMeta } from '@/shared/ui/status-meta';
import { eventKeys } from '../api/event-keys';
import { CreateEventForm } from '../components/CreateEventForm';
import { EventFilters } from '../components/EventFilters';
import { EventTable } from '../components/EventTable';
import { Pagination } from '@/shared/ui/Pagination';
import { readFilters, readPage, toEventQuery, type FilterValues } from '../filters';
import { useEvents } from '../hooks/useEvents';

const levels = [
  { value: '', label: 'All' },
  ...Object.entries(severityMeta).map(([value, meta]) => ({ value, label: meta.label })),
];

export function EventsPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const filters = readFilters(searchParams);
  const page = readPage(searchParams);
  const [moreOpen, setMoreOpen] = useState(
    Boolean(filters.machineId || filters.status || filters.from || filters.to),
  );
  const [createOpen, setCreateOpen] = useState(false);

  const { data, error, isPending, isFetching, isPlaceholderData, refetch } = useEvents(
    toEventQuery(filters, page),
  );
  const statusChanges = useIsMutating({ mutationKey: eventKeys.statusChange() });

  usePolling(() => refetch({ cancelRefetch: false }), {
    paused: isFetching || statusChanges > 0,
  });

  const lastPage = data && !isPlaceholderData ? data.totalPages : 0;

  useEffect(() => {
    if (lastPage > 0 && page > lastPage) {
      setSearchParams(
        (current) => {
          const next = new URLSearchParams(current);
          next.set('page', String(lastPage));
          return next;
        },
        { replace: true },
      );
    }
  }, [lastPage, page, setSearchParams]);

  function changeFilter(name: keyof FilterValues, value: string) {
    const next = new URLSearchParams(searchParams);
    if (value) next.set(name, value);
    else next.delete(name);
    next.delete('page');
    setSearchParams(next, { replace: true });
  }

  const hasFilters = Object.values(filters).some(Boolean);

  function clearFilters() {
    setSearchParams({}, { replace: true });
  }

  function changePage(nextPage: number) {
    const next = new URLSearchParams(searchParams);
    next.set('page', String(nextPage));
    setSearchParams(next);
  }

  function renderResults() {
    if (error) {
      return <ErrorState error={error} onRetry={() => void refetch()} retrying={isFetching} />;
    }
    if (isPending) return <Loading />;
    return (
      <>
        {data.items.length > 0 ? (
          <EventTable events={data.items} />
        ) : hasFilters ? (
          <EmptyState
            message="No events match these filters"
            hint="Try a wider time range or another machine, level or status."
            action={<Button onClick={clearFilters}>Clear filters</Button>}
          />
        ) : data.totalCount === 0 ? (
          <EmptyState message="No events yet" />
        ) : (
          <EmptyState message="No events match these filters" />
        )}
        {data.totalCount > 0 && (
          <Pagination
            page={page}
            totalPages={data.totalPages}
            shownCount={data.items.length}
            totalCount={data.totalCount}
            onPageChange={changePage}
          />
        )}
      </>
    );
  }

  return (
    <>
      <PageHeader
        title="Events"
        subtitle="Events from all machines"
        actions={
          !createOpen && (
            <Button variant="primary" onClick={() => setCreateOpen(true)}>
              New event
            </Button>
          )
        }
      />
      <div className="flex flex-col gap-5">
        {createOpen && <CreateEventForm onClose={() => setCreateOpen(false)} />}
        <div className="flex flex-wrap items-center gap-3">
          <PillGroup label="Level">
            {levels.map((level) => (
              <Pill
                key={level.label}
                active={filters.severity === level.value}
                onClick={() => changeFilter('severity', level.value)}
              >
                {level.label}
              </Pill>
            ))}
            <Pill active={moreOpen} onClick={() => setMoreOpen((open) => !open)}>
              More filters
            </Pill>
          </PillGroup>
        </div>
        {moreOpen && (
          <EventFilters filters={filters} onChange={changeFilter} onClear={clearFilters} />
        )}
        {renderResults()}
      </div>
    </>
  );
}
