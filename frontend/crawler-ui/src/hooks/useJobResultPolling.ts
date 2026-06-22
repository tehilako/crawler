import { useEffect, useState } from 'react';
import { fetchJobTree } from '../api';
import type { Job, PageTreeNode } from '../types';

const POLL_MS = 2000;

export function useJobResultPolling(jobId: string | null, job: Job | null) {
  const [tree, setTree] = useState<PageTreeNode[]>([]);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!jobId) {
      setTree([]);
      return;
    }

    let cancelled = false;
    let interval: ReturnType<typeof setInterval> | undefined;

    const refresh = async () => {
      try {
        const treeData = await fetchJobTree(jobId);
        if (cancelled)
          return;

        setTree(treeData);
        setError(null);
      } catch (e) {
        if (!cancelled)
          setError(e instanceof Error ? e.message : 'Failed to load result');
      }
    };

    void refresh();
    if (job?.currentStatus === 'Running' || job?.currentStatus === 'Pending') {
      interval = setInterval(() => {
        void refresh();
      }, POLL_MS);
    }

    return () => {
      cancelled = true;
      if (interval)
        clearInterval(interval);
    };
  }, [jobId, job?.currentStatus]);

  return { tree, error };
}
