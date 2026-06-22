import { useState } from 'react';
import { HistoryPage } from './pages/HistoryPage';
import { JobDetailsPage } from './pages/JobDetailsPage';
import { StartCrawlPage } from './pages/StartCrawlPage';
import { TreeViewPage } from './pages/TreeViewPage';
import type { Job } from './types';
import './App.css';

type View = 'start' | 'details' | 'history' | 'tree';

export default function App() {
  const [view, setView] = useState<View>('start');
  const [selectedId, setSelectedId] = useState<string | null>(null);

  const selectJob = (job: Job) => {
    setSelectedId(job.id);
    setView('details');
  };

  return (
    <div className="app">
      <header>
        <h1>Crawl Results</h1>
        <nav className="tabs">
          <button type="button" className={view === 'start' ? 'active' : ''} onClick={() => setView('start')}>
            Start Crawl
          </button>
          <button type="button" className={view === 'details' ? 'active' : ''} onClick={() => setView('details')}>
            Job Details
          </button>
          <button type="button" className={view === 'history' ? 'active' : ''} onClick={() => setView('history')}>
            History
          </button>
          <button type="button" className={view === 'tree' ? 'active' : ''} onClick={() => setView('tree')}>
            Tree View
          </button>
        </nav>
      </header>

      {view === 'start' && (
        <StartCrawlPage
          onCreated={(job) => {
            setSelectedId(job.id);
            setView('details');
          }}
        />
      )}
      {view === 'details' && (
        <JobDetailsPage jobId={selectedId} onOpenTree={() => setView('tree')} />
      )}
      {view === 'history' && (
        <HistoryPage selectedJobId={selectedId} onSelectJob={selectJob} />
      )}
      {view === 'tree' && <TreeViewPage jobId={selectedId} />}
    </div>
  );
}
