import { JobStatusText } from '../components/JobStatusText';
import { useJobPolling } from '../hooks/useJobPolling';

interface JobDetailsPageProps {
  jobId: string | null;
  onOpenTree: () => void;
}

export function JobDetailsPage({ jobId, onOpenTree }: JobDetailsPageProps) {
  const { job, error } = useJobPolling(jobId);

  return (
    <section className="panel">
      <h2>Job Details</h2>
      {!jobId && <p className="empty-state">Select a job to view details.</p>}
      {error && <p className="error">{error}</p>}
      {job && (
        <>
          <JobStatusText job={job} />
          <button type="button" onClick={onOpenTree}>
            Open tree view
          </button>
        </>
      )}
    </section>
  );
}
