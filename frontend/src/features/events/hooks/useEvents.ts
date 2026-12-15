import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { eventKeys } from '../api/event-keys';
import { getEvents } from '../api/events-api';
import type { EventQuery } from '../types';

export const EVENTS_REFRESH_MS = 5_000;

export function useEvents(query: EventQuery) {
  return useQuery({
    queryKey: eventKeys.list(query),
    queryFn: ({ signal }) => getEvents(query, signal),
    placeholderData: keepPreviousData,
    refetchInterval: EVENTS_REFRESH_MS,
  });
}
