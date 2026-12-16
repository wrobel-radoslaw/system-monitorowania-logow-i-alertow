import { CircleCheck, CircleX, Clock, type LucideIcon } from 'lucide-react';
import type { BadgeTone } from './Badge';

export type StatusMeta = { label: string; tone: BadgeTone; Icon?: LucideIcon };
type MetaMap = Record<string, StatusMeta>;

export const severityMeta: MetaMap = {
  CRITICAL: { label: 'Critical', tone: 'critical' },
  ERROR: { label: 'Error', tone: 'danger' },
  WARN: { label: 'Warning', tone: 'warn' },
  INFO: { label: 'Info', tone: 'info' },
};

export const eventStatusMeta: MetaMap = {
  NEW: { label: 'New', tone: 'warn' },
  ACKNOWLEDGED: { label: 'Acknowledged', tone: 'info' },
  RESOLVED: { label: 'Resolved', tone: 'success' },
};

export const deliveryStatusMeta: MetaMap = {
  PENDING: { label: 'Pending', tone: 'warn', Icon: Clock },
  SENT: { label: 'Sent', tone: 'success', Icon: CircleCheck },
  FAILED: { label: 'Failed', tone: 'danger', Icon: CircleX },
};

export const episodeStatusMeta: MetaMap = {
  OPEN: { label: 'Open', tone: 'warn' },
  INSUFFICIENT_DATA: { label: 'Insufficient data', tone: 'neutral' },
};

export const reportStatusMeta: MetaMap = {
  GENERATION_PENDING: { label: 'Queued', tone: 'info' },
  GENERATING: { label: 'Generating', tone: 'info' },
  READY: { label: 'Ready', tone: 'success' },
  GENERATION_FAILED: { label: 'Failed', tone: 'danger' },
  UNAVAILABLE: { label: 'AI unavailable', tone: 'neutral' },
};

export function metaFor(map: MetaMap, value: string): StatusMeta {
  return map[value] ?? { label: value || 'Unknown', tone: 'neutral' };
}

export function labelFor(map: MetaMap, value: string) {
  return metaFor(map, value).label;
}
