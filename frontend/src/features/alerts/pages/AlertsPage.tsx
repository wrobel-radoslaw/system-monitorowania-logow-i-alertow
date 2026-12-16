import { useState } from 'react';
import { ApiError } from '@/shared/lib/api-client';
import { usePolling } from '@/shared/lib/usePolling';
import { Button } from '@/shared/ui/Button';
import { EmptyState } from '@/shared/ui/EmptyState';
import { Loading } from '@/shared/ui/Loading';
import { PageHeader } from '@/shared/ui/PageHeader';
import { Spinner } from '@/shared/ui/Spinner';
import { AlertTable } from '../components/AlertTable';
import { useAlerts } from '../hooks/useAlerts';

function loadErrorMessage(error: Error) {
  if (error instanceof ApiError && error.status === 503) {
    return 'The database is unavailable. Try again later.';
  }
  return "Couldn't load alerts. Check your connection and try again.";
}

export function AlertsPage() {
  const { data, error, isFetching, refetch } = useAlerts();
  const [reloading, setReloading] = useState(false);

  usePolling(() => refetch({ cancelRefetch: false }), { paused: isFetching });

  async function reload() {
    setReloading(true);
    await refetch();
    setReloading(false);
  }

  const errorBox = error && (
    <div role="alert" className="flex flex-wrap items-center gap-3">
      <p className="text-danger">{loadErrorMessage(error)}</p>
      <Button onClick={() => void reload()} disabled={reloading}>
        Retry
      </Button>
    </div>
  );

  function renderContent() {
    if (!data) return error ? errorBox : <Loading />;
    return (
      <div className="flex flex-col gap-4">
        {errorBox}
        {data.length === 0 ? (
          <EmptyState
            message="No alerts yet."
            hint="Alerts appear here when an ERROR or CRITICAL event arrives."
          />
        ) : (
          <AlertTable alerts={data} />
        )}
      </div>
    );
  }

  return (
    <>
      <PageHeader
        title="Alerts"
        subtitle={
          data
            ? `Webhook alerts for ERROR and CRITICAL events · ${data.length} total`
            : 'Webhook alerts for ERROR and CRITICAL events'
        }
        actions={
          <Button onClick={() => void reload()} disabled={reloading}>
            {reloading && data && (
              <Spinner role="presentation" aria-hidden="true" className="text-current" />
            )}
            Refresh
          </Button>
        }
      />
      {renderContent()}
    </>
  );
}
