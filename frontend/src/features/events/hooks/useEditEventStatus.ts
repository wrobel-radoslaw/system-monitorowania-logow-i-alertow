import { useMutation, useQueryClient } from '@tanstack/react-query';
import { eventKeys } from '../api/event-keys';
import { changeEventStatus } from '../api/events-api';
import type { EventDto, EventStatus, PaginatedEventsDto } from '../types';

export function useEditEventStatus(event: EventDto) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (status: EventStatus) => changeEventStatus(event.eventId, event.status, status),
    onSuccess: (updated) => {
      queryClient.setQueryData(eventKeys.detail(updated.eventId), updated);
      queryClient.setQueriesData<PaginatedEventsDto>({ queryKey: eventKeys.lists() }, (page) =>
        page
          ? {
              ...page,
              items: page.items.map((item) => (item.eventId === updated.eventId ? updated : item)),
            }
          : page,
      );
      void queryClient.invalidateQueries({ queryKey: eventKeys.lists() });
    },
  });
}
