import { useQuery } from '@tanstack/react-query';
import { eventKeys } from '../api/event-keys';
import { getEvent } from '../api/events-api';

export function useEvent(eventId: string) {
  return useQuery({
    queryKey: eventKeys.detail(eventId),
    queryFn: ({ signal }) => getEvent(eventId, signal),
    enabled: eventId !== '',
  });
}
