export const EPISODE_STATUSES = ['OPEN', 'INSUFFICIENT_DATA'] as const;
export type EpisodeStatus = (typeof EPISODE_STATUSES)[number];

export const PENDING_REPORT_STATUSES = ['GENERATION_PENDING', 'GENERATING'];

export type EarlyWarningWindowDto = {
  windowStart: string;
  windowEnd: string;
  warnCount: number;
  eventIds: string[];
};

export type EarlyWarningDto = {
  episodeId: string;
  machineId: string;
  status: EpisodeStatus | (string & {});
  startedAt: string;
  detectedAt: string;
  lastUpdatedAt: string;
  endedAt: string | null;
  baselineWarnAverage: number | null;
  threshold: number | null;
  currentWarnCount: number;
  windowSeconds: number;
  baselineWindowCount: number;
  requiredConsecutiveWindows: number;
  ruleVersion: string;
  warningReason: string;
  sourceEventIds: string[];
  windows: EarlyWarningWindowDto[];
};

export type EarlyWarningReportDto = {
  episodeId: string;
  version: number;
  status: string;
  summary: string | null;
  hypotheses: string[];
  recommendedChecks: string[];
  dataLimitations: string[];
  createdAt: string;
  errorMessage: string | null;
};
