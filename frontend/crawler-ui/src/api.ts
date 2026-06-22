import type { CreateJobRequest, Job, JobHistory, PageTreeNode } from './types';

const API_BASE = import.meta.env.VITE_API_URL ?? '';

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${API_BASE}${path}`, {
    headers: { 'Content-Type': 'application/json', ...init?.headers },
    ...init,
  });

  if (!response.ok) {
    const text = await response.text();
    throw new Error(text || response.statusText);
  }

  return response.json() as Promise<T>;
}

export function fetchJobHistory(page: number, pageSize = 20): Promise<JobHistory> {
  return request<JobHistory>(`/jobs/history?page=${page}&pageSize=${pageSize}`);
}

export function fetchJob(jobId: string): Promise<Job> {
  return request<Job>(`/jobs/${jobId}`);
}

export function fetchJobTree(jobId: string): Promise<PageTreeNode[]> {
  return request<PageTreeNode[]>(`/jobs/${jobId}/result`);
}

export function createJob(body: CreateJobRequest): Promise<Job> {
  return request<Job>('/jobs', {
    method: 'POST',
    body: JSON.stringify(body),
  });
}
