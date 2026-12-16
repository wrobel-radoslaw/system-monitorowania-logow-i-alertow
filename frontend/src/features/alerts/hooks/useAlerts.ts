import { useQuery } from '@tanstack/react-query';
import { alertKeys } from '../api/alert-keys';
import { getAlerts } from '../api/alerts-api';

export function useAlerts() {
  return useQuery({
    queryKey: alertKeys.list(),
    queryFn: ({ signal }) => getAlerts(signal),
  });
}
