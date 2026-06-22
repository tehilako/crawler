import type { FormEvent } from 'react';
import { useState } from 'react';
import { createJob } from '../api';
import type { Job } from '../types';

interface StartCrawlPageProps {
  onCreated: (job: Job) => void;
}

export function StartCrawlPage({ onCreated }: StartCrawlPageProps) {
  const [inputUrl, setInputUrl] = useState('https://example.com');
  const [maxDepth, setMaxDepth] = useState(2);
  const [creating, setCreating] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    setCreating(true);
    try {
      const created = await createJob({ inputUrl, maxDepth });
      setError(null);
      onCreated(created);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to create job');
    } finally {
      setCreating(false);
    }
  };

  return (
    <section className="panel">
      <h2>Start Crawl</h2>
      {error && <p className="error">{error}</p>}
      <form className="create-form" onSubmit={handleSubmit}>
        <input
          type="url"
          value={inputUrl}
          onChange={(e) => setInputUrl(e.target.value)}
          placeholder="https://example.com"
          required
        />
        <input
          type="number"
          min={0}
          max={10}
          value={maxDepth}
          onChange={(e) => setMaxDepth(Number(e.target.value))}
          aria-label="Max depth"
        />
        <button type="submit" disabled={creating}>
          {creating ? 'Starting…' : 'Start crawl'}
        </button>
      </form>
    </section>
  );
}
