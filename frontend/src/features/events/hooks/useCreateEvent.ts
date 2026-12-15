import { useMutation, useQueryClient } from '@tanstack/react-query';
import { eventKeys } from '../api/event-keys';
import { createEvent } from '../api/events-api';
import type { CreateEventRequest } from '../types';

export function useCreateEvent() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (body: CreateEventRequest) => createEvent(body),
    onSuccess: (created) => {
      queryClient.setQueryData(eventKeys.detail(created.eventId), created);
      void queryClient.invalidateQueries({ queryKey: eventKeys.lists() });
    },
  });
}
