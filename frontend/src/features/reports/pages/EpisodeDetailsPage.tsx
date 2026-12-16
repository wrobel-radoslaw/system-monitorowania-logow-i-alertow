import { ArrowLeft, Printer } from 'lucide-react';
import { Link, useParams, useSearchParams } from 'react-router';
import { ApiError } from '@/shared/lib/api-client';
import { usePolling } from '@/shared/lib/usePolling';
import { Button } from '@/shared/ui/Button';
import { ErrorState } from '@/shared/ui/ErrorState';
import { Loading } from '@/shared/ui/Loading';
import { EpisodeFacts } from '../components/EpisodeFacts';
import { EpisodeTimeline } from '../components/EpisodeTimeline';
import { RelatedEvents } from '../components/RelatedEvents';
import { ReportPanel } from '../components/ReportPanel';
import { EpisodeStatusBadge } from '../components/StatusBadges';
import { REPORTS_PATH } from '../filters';
import { useEpisode, useReports } from '../hooks/useEarlyWarnings';

function readVersion(params: URLSearchParams) {
  const raw = params.get('version');
  if (raw === null) return undefined;
  const version = Number(raw);
  return Number.isInteger(version) && version >= 1 ? version : undefined;
}

export function EpisodeDetailsPage() {
  const { episodeId = '' } = useParams();
  const [searchParams, setSearchParams] = useSearchParams();
  const requestedVersion = readVersion(searchParams);
  const episode = useEpisode(episodeId);
  const history = useReports(episodeId);
  const episodeMissing = episode.error instanceof ApiError && episode.error.status === 404;

  usePolling(
    () =>
      Promise.all([
        episode.refetch({ cancelRefetch: false }),
        history.refetch({ cancelRefetch: false }),
      ]),
    { paused: episodeMissing || episode.isFetching || history.isFetching },
  );

  const listSearch = new URLSearchParams(searchParams);
  listSearch.delete('version');
  const backSearch = listSearch.toString();

  function selectVersion(version: number, latest: number) {
    const next = new URLSearchParams(searchParams);
    if (version === latest) next.delete('version');
    else next.set('version', String(version));
    setSearchParams(next);
  }

  function renderEpisode() {
    if (episodeMissing) {
      return (
        <p role="alert" className="text-muted">
          This episode no longer exists or could not be found.
        </p>
      );
    }
    if (episode.error && !episode.data) {
      return (
        <ErrorState
          error={episode.error}
          onRetry={() => void episode.refetch()}
          retrying={episode.isFetching}
        />
      );
    }
    if (episode.isPending) return <Loading />;
    return (
      <>
        <p className="flex flex-wrap items-center gap-3 text-muted">
          <EpisodeStatusBadge status={episode.data.status} />
          <span className="font-mono text-[13px] text-text">{episode.data.machineId}</span>
          <span className="min-w-0 truncate font-mono text-xs" title={episode.data.episodeId}>
            {episode.data.episodeId}
          </span>
        </p>
        <div className="grid grid-cols-[repeat(auto-fit,minmax(min(360px,100%),1fr))] gap-4">
          <EpisodeFacts episode={episode.data} />
          <EpisodeTimeline episode={episode.data} />
        </div>
      </>
    );
  }

  return (
    <>
      <header className="mb-5 flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-3">
          <Link
            to={backSearch ? `${REPORTS_PATH}?${backSearch}` : REPORTS_PATH}
            aria-label="Back to reports"
            title="Back to reports"
            className="flex size-10 shrink-0 items-center justify-center rounded-lg border border-border text-text transition-colors duration-150 hover:border-muted hover:bg-hover print:hidden"
          >
            <ArrowLeft aria-hidden="true" className="size-5" />
          </Link>
          <h1 className="text-2xl font-bold md:text-[30px]">Early-warning episode</h1>
        </div>
        {episode.data && (
          <Button onClick={() => window.print()} className="print:hidden">
            <Printer aria-hidden="true" className="size-4" />
            Print / Save as PDF
          </Button>
        )}
      </header>
      <div className="flex flex-col gap-4">
        {renderEpisode()}
        {!episodeMissing && (
          <ReportPanel
            episodeId={episodeId}
            history={history}
            requestedVersion={requestedVersion}
            onSelectVersion={selectVersion}
          />
        )}
        {episode.data && <RelatedEvents episode={episode.data} />}
      </div>
    </>
  );
}
