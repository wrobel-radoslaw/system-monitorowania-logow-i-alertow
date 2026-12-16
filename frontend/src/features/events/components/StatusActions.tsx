import { ApiError } from '@/shared/lib/api-client';
import { Button } from '@/shared/ui/Button';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Spinner } from '@/shared/ui/Spinner';
import { useEditEventStatus } from '../hooks/useEditEventStatus';
import type { EventDto, EventStatus } from '../types';

type Action = { label: string; to: EventStatus; primary?: boolean };

const actionsFor: Record<EventStatus, Action[]> = {
  NEW: [
    { label: 'Acknowledge', to: 'ACKNOWLEDGED', primary: true },
    { label: 'Resolve', to: 'RESOLVED' },
  ],
  ACKNOWLEDGED: [{ label: 'Resolve', to: 'RESOLVED', primary: true }],
  RESOLVED: [],
};

const messageFor: Partial<Record<number, string>> = {
  400: 'This status change is not allowed.',
  404: 'This event no longer exists.',
  409: "The event's status was changed by someone else. Refresh to see the current state.",
};

function StatusError({ error }: { error: Error }) {
  const message = error instanceof ApiError ? messageFor[error.status] : undefined;
  if (!message) return <ErrorState error={error} />;
  return (
    <p role="alert" className="text-danger">
      {message}
    </p>
  );
}

export function StatusActions({ event }: { event: EventDto }) {
  const mutation = useEditEventStatus(event);
  const actions = actionsFor[event.status];

  if (actions.length === 0) {
    return <p className="text-sm text-muted">Resolved. No further status changes.</p>;
  }

  return (
    <div className="flex flex-col gap-3">
      <div role="group" aria-label="Change status" className="flex flex-wrap gap-2">
        {actions.map((action) => (
          <Button
            key={action.to}
            variant={action.primary ? 'primary' : 'default'}
            disabled={mutation.isPending}
            onClick={() => mutation.mutate(action.to)}
          >
            {mutation.isPending && mutation.variables === action.to && (
              <Spinner role="presentation" aria-hidden="true" className="text-current" />
            )}
            {action.label}
          </Button>
        ))}
      </div>
      {mutation.error && <StatusError error={mutation.error} />}
    </div>
  );
}
