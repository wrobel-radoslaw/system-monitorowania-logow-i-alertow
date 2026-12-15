import { Spinner } from './Spinner';

export function Loading() {
  return (
    <p role="status" className="flex items-center gap-2 text-muted">
      <Spinner role="presentation" aria-hidden="true" />
      Loading...
    </p>
  );
}
