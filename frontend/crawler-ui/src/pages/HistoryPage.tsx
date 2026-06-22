import { useCallback, useEffect, useState } from 'react';
import { fetchJobHistory } from '../api';
import type { Job, JobHistory } from '../types';

interface HistoryPageProps {
  selectedJobId: string | null;
  onSelectJob: (job: Job) => void;
}

export function HistoryPage({ selectedJobId, onSelectJob }: HistoryPageProps) {
  const [page, setPage] = useState(1);
  const [history, setHistory] = useState<JobHistory | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadHistory = useCallback(async () => {
    try {
      const data = await fetchJobHistory(page);
      setHistory(data);
      setError(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to load history');
    }
  }, [page]);

  useEffect(() => {
    void loadHistory();
  }, [loadHistory]);

  const canGoNext = history ? page * history.pageSize < history.totalItems : false;

  return (
    <section className="panel">
      <h2>History</h2>
      {error && <p className="error">{error}</p>}
      <ul className="job-list">
        {history?.items.map((job) => (
          <li key={job.id}>
            <button
              type="button"
              className={selectedJobId === job.id ? 'selected' : ''}
              onClick={() => onSelectJob(job)}
            >
              <span className="job-url">{job.inputUrl}</span>
              <span className="job-meta">
                {job.currentStatus} · PagesProcessed: {job.pagesProcessed}
              </span>
            </button>
          </li>
        ))}
      </ul>
      <div className="pagination">
        <button type="button" disabled={page === 1} onClick={() => setPage((p) => p - 1)}>
          Previous
        </button>
        <span>Page {page}</span>
        <button type="button" disabled={!canGoNext} onClick={() => setPage((p) => p + 1)}>
          Next
        </button>
      </div>
    </section>
  );
}
