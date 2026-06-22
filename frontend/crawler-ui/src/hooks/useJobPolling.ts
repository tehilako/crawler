import { useEffect, useState } from 'react';
import { fetchJob } from '../api';
import type { Job } from '../types';

const POLL_MS = 2000;

export function useJobPolling(jobId: string | null) {
  const [job, setJob] = useState<Job | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!jobId) {
      setJob(null);
      return;
    }

    let cancelled = false;
    let interval: ReturnType<typeof setInterval> | undefined;

    const refresh = async () => {
      try {
        const jobData = await fetchJob(jobId);
        if (cancelled)
          return;

        setJob(jobData);
        setError(null);

        if (
          jobData.currentStatus !== 'Running' &&
          jobData.currentStatus !== 'Pending' &&
          interval
        )
          clearInterval(interval);
      } catch (e) {
        if (!cancelled)
          setError(e instanceof Error ? e.message : 'Failed to load job');
      }
    };

    void refresh();
    interval = setInterval(() => {
      void refresh();
    }, POLL_MS);

    return () => {
      cancelled = true;
      if (interval)
        clearInterval(interval);
    };
  }, [jobId]);

  return { job, error };
}
