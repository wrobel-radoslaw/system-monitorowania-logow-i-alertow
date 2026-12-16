import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ApiError } from '@/shared/lib/api-client';
import { eventKeys } from '../api/event-keys';
import { changeEventStatus, getEvent } from '../api/events-api';
import type { EventDto, EventStatus, PaginatedEventsDto } from '../types';

export function useEditEventStatus(event: EventDto) {
  const queryClient = useQueryClient();
  const [refreshFailed, setRefreshFailed] = useState(false);

  function store(saved: EventDto) {
    queryClient.setQueryData(eventKeys.detail(saved.eventId), saved);
    queryClient.setQueriesData<PaginatedEventsDto>({ queryKey: eventKeys.lists() }, (page) =>
      page
        ? {
            ...page,
            items: page.items.map((item) => (item.eventId === saved.eventId ? saved : item)),
          }
        : page,
    );
  }

  const mutation = useMutation({
    mutationKey: eventKeys.statusChange(),
    onMutate: () => {
      setRefreshFailed(false);
      return queryClient.cancelQueries({ queryKey: eventKeys.lists() });
    },
    mutationFn: (status: EventStatus) => changeEventStatus(event.eventId, event.status, status),
    onSuccess: (updated) => {
      store(updated);
      void queryClient.invalidateQueries({ queryKey: eventKeys.lists() });
    },
    onError: async (error) => {
      if (!(error instanceof ApiError && error.status === 409)) return;
      try {
        store(await getEvent(event.eventId));
      } catch {
        setRefreshFailed(true);
      }
    },
  });

  return { ...mutation, refreshFailed };
}
