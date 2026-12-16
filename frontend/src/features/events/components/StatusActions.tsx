import { ApiError } from '@/shared/lib/api-client';
import { Button } from '@/shared/ui/Button';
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

const SAVE_FAILED_MESSAGE = "Couldn't save the status change. Check your connection and try again.";
const CONFLICT_MESSAGE =
  "The event's status was changed in the meantime. The current status is shown above. Choose an action again if needed.";
const CONFLICT_REFRESH_FAILED_MESSAGE =
  "The event's status was changed in the meantime, and the current status couldn't be loaded. Showing the last saved status. Reload the page to try again.";

const messageFor: Partial<Record<number, string>> = {
  400: 'This status change is not allowed.',
  404: 'This event no longer exists.',
};

function statusErrorMessage(error: Error, refreshFailed: boolean) {
  if (!(error instanceof ApiError)) return SAVE_FAILED_MESSAGE;
  if (error.status === 409)
    return refreshFailed ? CONFLICT_REFRESH_FAILED_MESSAGE : CONFLICT_MESSAGE;
  return messageFor[error.status] ?? SAVE_FAILED_MESSAGE;
}

export function StatusActions({ event }: { event: EventDto }) {
  const mutation = useEditEventStatus(event);
  const actions = actionsFor[event.status];

  const errorMessage = mutation.error && (
    <p role="alert" className="text-danger">
      {statusErrorMessage(mutation.error, mutation.refreshFailed)}
    </p>
  );

  if (actions.length === 0) {
    return (
      <div className="flex flex-col gap-3">
        <p className="text-sm text-muted">Resolved. No further status changes.</p>
        {errorMessage}
      </div>
    );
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
      {errorMessage}
    </div>
  );
}
