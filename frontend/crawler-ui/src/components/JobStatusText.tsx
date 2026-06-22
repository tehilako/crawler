import type { Job } from '../types';

function statusClass(status: string): string {
  return status.toLowerCase();
}

export function JobStatusText({ job }: { job: Job }) {
  return (
    <div className="detail-header">
      <span className={`status-badge ${statusClass(job.currentStatus)}`}>
        {job.currentStatus}
      </span>
      <p>{job.inputUrl} · depth {job.maxDepth}</p>
      <p>Status: {job.currentStatus}</p>
      <p>PagesProcessed: {job.pagesProcessed}</p>
      {job.failureReason && <p className="error">{job.failureReason}</p>}
    </div>
  );
}
