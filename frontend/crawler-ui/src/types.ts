export interface PageTreeNode {
  id: string;
  url: string;
  domainLinkRatio: number;
  children: PageTreeNode[];
}

export interface Job {
  id: string;
  inputUrl: string;
  maxDepth: number;
  currentStatus: string;
  failureReason: string | null;
  createdAt: string;
  startedAt: string | null;
  completedAt: string | null;
  pagesProcessed: number;
}

export interface JobHistory {
  page: number;
  pageSize: number;
  totalItems: number;
  items: Job[];
}

export interface CreateJobRequest {
  inputUrl: string;
  maxDepth: number;
}
