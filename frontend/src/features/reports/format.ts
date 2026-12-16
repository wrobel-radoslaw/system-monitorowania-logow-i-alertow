import type { EarlyWarningWindowDto } from './types';

export function eventPath(eventId: string) {
  return `/events/${encodeURIComponent(eventId)}`;
}

export function windowRange(window: EarlyWarningWindowDto) {
  const time = (value: string) => new Date(value).toLocaleTimeString();
  return `${time(window.windowStart)}–${time(window.windowEnd)}`;
}
