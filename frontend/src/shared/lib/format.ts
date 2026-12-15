export function formatTimestamp(timestamp: string) {
  return new Date(timestamp).toLocaleString();
}

export function formatTime(timestamp: string) {
  const date = new Date(timestamp);
  const pad = (value: number, length = 2) => String(value).padStart(length, '0');
  return `${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}.${pad(date.getMilliseconds(), 3)}`;
}
