import { useEffect, type ReactNode } from 'react';
import type { UseQueryResult } from '@tanstack/react-query';
import { ApiError } from '@/shared/lib/api-client';
import { formatTimestamp } from '@/shared/lib/format';
import { usePolling } from '@/shared/lib/usePolling';
import { Badge } from '@/shared/ui/Badge';
import { Button } from '@/shared/ui/Button';
import { Card } from '@/shared/ui/Card';
import { CardTitle } from '@/shared/ui/CardTitle';
import { Loading } from '@/shared/ui/Loading';
import { Spinner } from '@/shared/ui/Spinner';
import { useReport } from '../hooks/useEarlyWarnings';
import { PENDING_REPORT_STATUSES, type EarlyWarningReportDto } from '../types';
import { SectionLabel } from './EpisodeFacts';
import { ReportVersions } from './ReportVersions';

const LOAD_FAILED = "Couldn't load the AI report. The facts above are not affected.";

function PanelMessage({
  children,
  tone = 'muted',
}: {
  children: ReactNode;
  tone?: 'muted' | 'danger';
}) {
  return <p className={tone === 'danger' ? 'text-danger' : 'text-muted'}>{children}</p>;
}

function RetryBox({
  message,
  onRetry,
  retrying,
}: {
  message: string;
  onRetry: () => void;
  retrying: boolean;
}) {
  return (
    <div role="alert" className="flex flex-wrap items-center gap-3">
      <p className="text-danger">{message}</p>
      <Button onClick={onRetry} disabled={retrying} className="print:hidden">
        Retry
      </Button>
    </div>
  );
}

function AiList({
  title,
  items,
  ordered = false,
  hypothesis = false,
}: {
  title: string;
  items: string[];
  ordered?: boolean;
  hypothesis?: boolean;
}) {
  if (items.length === 0) return null;
  const List = ordered ? 'ol' : 'ul';
  return (
    <section className="flex flex-col gap-2">
      <h3 className="text-sm font-semibold">{title}</h3>
      <List className={`flex flex-col gap-2 pl-5 ${ordered ? 'list-decimal' : 'list-disc'}`}>
        {items.map((item, index) => (
          <li key={index} className="leading-normal">
            {hypothesis && (
              <span className="mr-2 align-middle">
                <Badge tone="warn">Hypothesis</Badge>
              </span>
            )}
            {item}
          </li>
        ))}
      </List>
    </section>
  );
}

function ReportBody({ report }: { report: EarlyWarningReportDto }) {
  useEffect(() => {
    if (report.errorMessage) {
      console.warn(`AI report v${report.version} for ${report.episodeId}:`, report.errorMessage);
    }
  }, [report.episodeId, report.version, report.errorMessage]);

  if (PENDING_REPORT_STATUSES.includes(report.status)) {
    return (
      <p role="status" className="flex items-center gap-2 text-muted">
        <Spinner role="presentation" aria-hidden="true" />
        Report is being generated…
      </p>
    );
  }
  if (report.status === 'GENERATION_FAILED') {
    return (
      <PanelMessage tone="danger">
        AI report generation failed. The facts and timeline above are still valid.
      </PanelMessage>
    );
  }
  if (report.status === 'UNAVAILABLE') {
    return (
      <PanelMessage>
        AI reports are not configured on the server. The facts and timeline above are still valid.
      </PanelMessage>
    );
  }

  const empty =
    !report.summary &&
    report.hypotheses.length === 0 &&
    report.recommendedChecks.length === 0 &&
    report.dataLimitations.length === 0;
  if (empty) return <PanelMessage>This report has no content.</PanelMessage>;

  return (
    <div className="flex flex-col gap-5">
      {report.summary && (
        <section className="flex flex-col gap-2">
          <h3 className="text-sm font-semibold">Summary</h3>
          <p className="leading-normal">{report.summary}</p>
        </section>
      )}
      <AiList title="AI hypotheses – verify" items={report.hypotheses} hypothesis />
      <AiList title="Recommended checks" items={report.recommendedChecks} ordered />
      <AiList title="Data limitations" items={report.dataLimitations} />
    </div>
  );
}

type ReportPanelProps = {
  episodeId: string;
  history: UseQueryResult<EarlyWarningReportDto[]>;
  requestedVersion: number | undefined;
  onSelectVersion: (version: number, latest: number) => void;
};

export function ReportPanel({
  episodeId,
  history,
  requestedVersion,
  onSelectVersion,
}: ReportPanelProps) {
  const reports = history.data ?? [];
  const latest = reports.reduce((max, report) => Math.max(max, report.version), 0);
  const known =
    requestedVersion !== undefined && reports.some((r) => r.version === requestedVersion);
  const selected = known ? requestedVersion : latest || undefined;
  const report = useReport(episodeId, selected);
  const pending = report.data ? PENDING_REPORT_STATUSES.includes(report.data.status) : false;

  usePolling(() => report.refetch({ cancelRefetch: false }), {
    paused: !pending || report.isFetching,
  });

  function renderReport() {
    if (report.isPending) return <Loading />;
    if (report.error && !report.data) {
      const message =
        report.error instanceof ApiError && report.error.status === 404
          ? 'This report version no longer exists.'
          : LOAD_FAILED;
      return (
        <RetryBox
          message={message}
          onRetry={() => void report.refetch()}
          retrying={report.isFetching}
        />
      );
    }
    return (
      <>
        <p className="mb-4 text-[13px] text-muted">
          Version {report.data.version} · created {formatTimestamp(report.data.createdAt)}
        </p>
        <ReportBody report={report.data} />
      </>
    );
  }

  function renderContent() {
    if (history.isPending) return <Loading />;
    if (history.error && !history.data) {
      return (
        <RetryBox
          message={LOAD_FAILED}
          onRetry={() => void history.refetch()}
          retrying={history.isFetching}
        />
      );
    }
    if (reports.length === 0 || selected === undefined) {
      return <PanelMessage>No report yet for this episode.</PanelMessage>;
    }
    return (
      <div className="grid grid-cols-1 gap-5 md:grid-cols-[1fr_220px]">
        <div className="min-w-0">{renderReport()}</div>
        <ReportVersions
          reports={reports}
          selected={selected}
          latest={latest}
          onSelect={(version) => onSelectVersion(version, latest)}
        />
      </div>
    );
  }

  return (
    <Card variant="notice">
      <div className="mb-4 flex flex-wrap items-baseline justify-between gap-2">
        <CardTitle>AI report</CardTitle>
        <SectionLabel>AI-generated – verify before acting</SectionLabel>
      </div>
      {requestedVersion !== undefined && history.data && !known && reports.length > 0 && (
        <p className="mb-3 text-[13px] text-muted">
          Version {requestedVersion} was not found. Showing the latest version.
        </p>
      )}
      {renderContent()}
    </Card>
  );
}
