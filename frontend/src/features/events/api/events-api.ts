import { apiFetch } from '@/shared/lib/api-client';
import type {
  CreateEventRequest,
  EventDto,
  EventQuery,
  EventStatus,
  PaginatedEventsDto,
} from '../types';

function toSearchString(query: EventQuery) {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined) params.set(key, String(value));
  }
  const search = params.toString();
  return search ? `?${search}` : '';
}

export function getEvents(query: EventQuery, signal?: AbortSignal) {
  return apiFetch<PaginatedEventsDto>(`/api/events${toSearchString(query)}`, { signal });
}

export function getEvent(eventId: string, signal?: AbortSignal) {
  return apiFetch<EventDto>(`/api/events/${encodeURIComponent(eventId)}`, { signal });
}

export function createEvent(body: CreateEventRequest) {
  return apiFetch<EventDto>('/api/events', {
    method: 'POST',
    body: JSON.stringify(body),
  });
}

export function changeEventStatus(
  eventId: string,
  expectedStatus: EventStatus,
  status: EventStatus,
) {
  return apiFetch<EventDto>(`/api/events/${encodeURIComponent(eventId)}/status`, {
    method: 'PATCH',
    body: JSON.stringify({ expectedStatus, status }),
  });
}
