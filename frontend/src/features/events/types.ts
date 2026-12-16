export const SEVERITIES = ['INFO', 'WARN', 'ERROR', 'CRITICAL'] as const;
export type Severity = (typeof SEVERITIES)[number];

export const EVENT_STATUSES = ['NEW', 'ACKNOWLEDGED', 'RESOLVED'] as const;
export type EventStatus = (typeof EVENT_STATUSES)[number];

export const MACHINE_IDS = ['press-01', 'lathe-02', 'cnc-03', 'conveyor-04'] as const;

export type EventDto = {
  eventId: string;
  machineId: string;
  timestamp: string;
  severity: Severity;
  code: string;
  message: string;
  status: EventStatus;
};

export type PaginatedEventsDto = {
  items: EventDto[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
};

export type EventQuery = {
  machineId?: string;
  severity?: Severity;
  status?: EventStatus;
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
};

export type CreateEventRequest = {
  eventId?: string;
  machineId: string;
  timestamp: string;
  severity: Severity;
  code: string;
  message: string;
};

export type { FilterValues } from './filters';
