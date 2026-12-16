export const EVENTS_PATH = '/events';

export function detailsPath(eventId: string, search = '') {
  return `${EVENTS_PATH}/${encodeURIComponent(eventId)}${search}`;
}

export function listPath(search = '') {
  return `${EVENTS_PATH}${search}`;
}
