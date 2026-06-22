import { JobStatusText } from '../components/JobStatusText';
import { PageTree } from '../components/PageTree';
import { useJobPolling } from '../hooks/useJobPolling';
import { useJobResultPolling } from '../hooks/useJobResultPolling';

export function TreeViewPage({ jobId }: { jobId: string | null }) {
  const { job, error: jobError } = useJobPolling(jobId);
  const { tree, error: treeError } = useJobResultPolling(jobId, job);

  const emptyMessage = () => {
    if (!job)
      return null;

    if (job.currentStatus === 'Running' || job.currentStatus === 'Pending')
      return 'Crawling in progress…';

    return 'No pages discovered';
  };

  return (
    <section className="panel">
      <h2>Tree View</h2>
      {!jobId && <p className="empty-state">Select a job to view its crawl tree.</p>}
      {jobError && <p className="error">{jobError}</p>}
      {treeError && <p className="error">{treeError}</p>}
      {job && <JobStatusText job={job} />}
      {tree.length > 0 ? (
        <PageTree nodes={tree} />
      ) : (
        <p className="empty-state">{emptyMessage()}</p>
      )}
    </section>
  );
}
