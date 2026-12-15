import {
  EVENT_STATUSES,
  MACHINE_IDS,
  SEVERITIES,
  type EventQuery,
  type EventStatus,
  type Severity,
} from './types';

export const PAGE_SIZE = 10;

export type FilterValues = {
  machineId: string;
  severity: string;
  status: string;
  from: string;
  to: string;
};

function oneOf(allowed: readonly string[], value: string | null) {
  return value !== null && allowed.includes(value) ? value : '';
}

function validDate(value: string | null) {
  return value !== null && !Number.isNaN(Date.parse(value)) ? value : '';
}

export function readFilters(params: URLSearchParams): FilterValues {
  return {
    machineId: oneOf(MACHINE_IDS, params.get('machineId')),
    severity: oneOf(SEVERITIES, params.get('severity')),
    status: oneOf(EVENT_STATUSES, params.get('status')),
    from: validDate(params.get('from')),
    to: validDate(params.get('to')),
  };
}

export function readPage(params: URLSearchParams) {
  const page = Number(params.get('page'));
  return Number.isInteger(page) && page >= 1 ? page : 1;
}

function toUtc(value: string) {
  return value ? new Date(value).toISOString() : undefined;
}

export function toEventQuery(filters: FilterValues, page: number): EventQuery {
  return {
    machineId: filters.machineId || undefined,
    severity: (filters.severity as Severity) || undefined,
    status: (filters.status as EventStatus) || undefined,
    from: toUtc(filters.from),
    to: toUtc(filters.to),
    page,
    pageSize: PAGE_SIZE,
  };
}
