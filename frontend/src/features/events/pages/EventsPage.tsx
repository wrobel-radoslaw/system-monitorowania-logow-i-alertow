import { useState } from 'react';
import { useSearchParams } from 'react-router';
import { Button } from '@/shared/ui/Button';
import { EmptyState } from '@/shared/ui/EmptyState';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Loading } from '@/shared/ui/Loading';
import { PageHeader } from '@/shared/ui/PageHeader';
import { Pill } from '@/shared/ui/Pill';
import { PillGroup } from '@/shared/ui/PillGroup';
import { CreateEventForm } from '../components/CreateEventForm';
import { EventFilters } from '../components/EventFilters';
import { EventTable } from '../components/EventTable';
import { Pagination } from '../components/Pagination';
import { readFilters, readPage, toEventQuery, type FilterValues } from '../filters';
import { useEvents } from '../hooks/useEvents';

const levels = [
  { value: '', label: 'All' },
  { value: 'CRITICAL', label: 'Critical' },
  { value: 'ERROR', label: 'Errors' },
  { value: 'WARN', label: 'Warnings' },
  { value: 'INFO', label: 'Info' },
];

export function EventsPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const filters = readFilters(searchParams);
  const page = readPage(searchParams);
  const [moreOpen, setMoreOpen] = useState(
    Boolean(filters.machineId || filters.status || filters.from || filters.to),
  );
  const [createOpen, setCreateOpen] = useState(false);

  const { data, error, isPending } = useEvents(toEventQuery(filters, page));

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
    if (error) return <ErrorState error={error} />;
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
