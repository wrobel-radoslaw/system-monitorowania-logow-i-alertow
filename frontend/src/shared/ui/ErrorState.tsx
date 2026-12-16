import { getErrorMessage } from '@/shared/lib/api-client';
import { Button } from './Button';

type ErrorStateProps = {
  error: unknown;
  onRetry?: () => void;
  retrying?: boolean;
};

export function ErrorState({ error, onRetry, retrying = false }: ErrorStateProps) {
  if (!onRetry) {
    return (
      <p role="alert" className="text-danger">
        {getErrorMessage(error)}
      </p>
    );
  }

  return (
    <div role="alert" className="flex flex-wrap items-center gap-3">
      <p className="text-danger">{getErrorMessage(error)}</p>
      <Button onClick={onRetry} disabled={retrying}>
        Retry
      </Button>
    </div>
  );
}
