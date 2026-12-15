import { ArrowLeft } from 'lucide-react';
import { Link, useLocation, useParams } from 'react-router';
import { ApiError } from '@/shared/lib/api-client';
import { formatTimestamp } from '@/shared/lib/format';
import { Button } from '@/shared/ui/Button';
import { Card } from '@/shared/ui/Card';
import { Loading } from '@/shared/ui/Loading';
import { SeverityBadge } from '@/shared/ui/SeverityBadge';
import { StatusActions } from '../components/StatusActions';
import { EventStatusBadge } from '@/shared/ui/EventStatusBadge';
import { listPath } from '../details-link';
import { useEvent } from '../hooks/useEvent';
import type { EventDto } from '../types';

const NOT_FOUND_MESSAGE = 'This event no longer exists or could not be found.';
const LOAD_FAILED_MESSAGE = "Couldn't load event details. Check your connection and try again.";

function EventFields({ event }: { event: EventDto }) {
  const mono = 'font-mono text-[13px]';
  const fields = [
    { label: 'Event ID', value: <span className={mono}>{event.eventId}</span> },
    { label: 'Time', value: formatTimestamp(event.timestamp) },
    { label: 'Machine', value: <span className={mono}>{event.machineId}</span> },
    { label: 'Level', value: <SeverityBadge severity={event.severity} /> },
    { label: 'Code', value: <span className={mono}>{event.code}</span> },
    { label: 'Message', value: <span className={mono}>{event.message}</span> },
    { label: 'Status', value: <EventStatusBadge status={event.status} /> },
  ];

  return (
    <Card>
      <dl className="grid grid-cols-1 items-baseline gap-x-8 gap-y-1 sm:grid-cols-[max-content_1fr] sm:gap-y-3">
        {fields.map((field) => (
          <div key={field.label} className="contents">
            <dt className="mt-3 text-sm text-muted first:mt-0 sm:mt-0">{field.label}</dt>
            <dd className="break-words">{field.value}</dd>
          </div>
        ))}
      </dl>
    </Card>
  );
}

export function EventDetailsPage() {
  const { eventId = '' } = useParams();
  const { search } = useLocation();
  const { data, error, isPending, isFetching, refetch } = useEvent(eventId);

  function renderContent() {
    if (error instanceof ApiError && error.status === 404) {
      return (
        <p role="alert" className="text-muted">
          {NOT_FOUND_MESSAGE}
        </p>
      );
    }
    if (error) {
      return (
        <div role="alert" className="flex flex-col items-start gap-3">
          <p className="text-danger">{LOAD_FAILED_MESSAGE}</p>
          <Button onClick={() => void refetch()} disabled={isFetching}>
            Retry
          </Button>
        </div>
      );
    }
    if (isPending) return <Loading />;
    return (
      <div className="flex flex-col gap-4">
        <EventFields event={data} />
        <StatusActions key={data.eventId} event={data} />
      </div>
    );
  }

  return (
    <>
      <header className="mb-5 flex items-center gap-3">
        <Link
          to={listPath(search)}
          aria-label="Back to events"
          title="Back to events"
          className="flex size-10 shrink-0 items-center justify-center rounded-lg border border-border text-text transition-colors duration-150 hover:border-muted hover:bg-hover"
        >
          <ArrowLeft aria-hidden="true" className="size-5" />
        </Link>
        <h1 className="text-2xl font-bold md:text-[30px]">Event details</h1>
      </header>
      {renderContent()}
    </>
  );
}
