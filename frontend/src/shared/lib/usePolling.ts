import { useEffect, useRef } from 'react';

export const POLL_INTERVAL_MS = 7_000;

type PollingOptions = { paused?: boolean };

export function usePolling(tick: () => Promise<unknown>, { paused = false }: PollingOptions = {}) {
  const tickRef = useRef(tick);
  const pausedRef = useRef(paused);

  useEffect(() => {
    tickRef.current = tick;
    pausedRef.current = paused;
  });

  useEffect(() => {
    let timer: ReturnType<typeof setTimeout> | undefined;
    let stopped = false;

    async function run() {
      if (!pausedRef.current && document.visibilityState !== 'hidden') {
        await tickRef.current().catch(() => undefined);
      }
      if (!stopped) timer = setTimeout(run, POLL_INTERVAL_MS);
    }

    timer = setTimeout(run, POLL_INTERVAL_MS);
    return () => {
      stopped = true;
      clearTimeout(timer);
    };
  }, []);
}
