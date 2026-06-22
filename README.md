# Web Crawler Assignment

## Overview

A distributed web crawler built with:

- .NET 8
- React
- RabbitMQ
- PostgreSQL
- Docker Compose

The system allows users to submit crawl jobs, process them asynchronously, store discovered pages and relationships, and visualize the results as a tree structure.

## Architecture

```text
React UI
    |
    v
ASP.NET Core API
    |
    v
RabbitMQ
    |
    v
Crawl Worker
    |
    v
PostgreSQL
```

### API

- Creates crawl jobs.
- Exposes job status and history.
- Returns hierarchical crawl results for the UI.
- Runs database migrations on startup.

### Worker

- Consumes crawl job messages from RabbitMQ.
- Performs breadth-first crawling.
- Fetches HTML pages and extracts links.
- Calculates Domain Link Ratio for each crawled page.
- Persists pages, edges, and job progress.

## Database Model

### Jobs

Stores crawl job lifecycle and progress:

- input URL
- max depth
- status
- created, started, and completed timestamps
- optional failure reason
- processed page count

### Pages

Stores discovered pages and their calculated Domain Link Ratio.

### Edges

Stores parent -> child page relationships used to reconstruct the crawl tree.

## Running Locally

Start the backend services:

```bash
docker compose up --build
```

Services started by Docker Compose:

- API: `http://localhost:5000`
- PostgreSQL: `localhost:5432`
- RabbitMQ: `localhost:5672`
- RabbitMQ Management UI: `http://localhost:15672` (`guest` / `guest`)
- Worker: internal service with health checks

Run the React UI separately:

```bash
cd frontend/crawler-ui
npm install
npm run dev
```

If needed, point the UI to the API with:

```bash
VITE_API_URL=http://localhost:5000
```

## API Endpoints

Create a job:

```http
POST /jobs
```

Request:

```json
{
  "inputUrl": "https://example.com",
  "maxDepth": 2
}
```

`maxDepth` defaults to `2` when omitted.

Response:

```json
{
  "id": "guid",
  "inputUrl": "https://example.com",
  "maxDepth": 2,
  "currentStatus": "Pending",
  "failureReason": null,
  "createdAt": "2026-06-21T00:00:00Z",
  "startedAt": null,
  "completedAt": null,
  "pagesProcessed": 0
}
```

Other endpoints:

- `GET /jobs/{jobId}` - read job status and summary.
- `GET /jobs/{jobId}/result` - read hierarchical crawl tree.
- `GET /jobs/history?page=1&pageSize=20` - list job history, most recent first.
- `GET /health` - service health endpoint.

## Message Schema

One RabbitMQ message is published per crawl job. The worker performs the full BFS crawl internally.

```json
{
  "JobId": "guid",
  "Url": "https://example.com",
  "MaxDepth": 2
}
```

Queue configuration:

- Job queue: `crawler.jobs`
- Dead-letter exchange: `crawler.jobs.dlx`
- Dead-letter queue: `crawler.jobs.dlq`

## Crawling Rules

- Crawl HTML pages only.
- Default crawl depth is `2`.
- Ignore `mailto:`, `tel:`, JavaScript, and other non-http(s) links.
- Normalize URLs by resolving relative links, lowercasing the host, and removing fragments.
- Do not reprocess the same normalized URL within a job.
- Stop at the configured max page safety limit. The default is `200`.
- Use HTTP timeouts and retries for transient fetch failures.

## Domain Link Ratio

For each crawled page:

```text
Domain Link Ratio = same-domain outgoing links / total outgoing links
```

The starting domain is the host of the initial job URL. If a page has zero outgoing links, the ratio is `0`.

## Reliability

### Idempotency

The system assumes at-least-once message delivery.

Duplicate processing is mitigated by:

- Atomic job claiming from `Pending` to `Running`.
- Ignoring duplicate messages for terminal jobs.
- Resetting stale running jobs for retry.
- Unique index on `(JobId, Url)` for pages.
- Unique index on `(JobId, ParentPageId, ChildPageId)` for edges.
- In-memory visited URL set during each crawl run.

### Retry Policy

Transient failures include:

- HTTP timeouts.
- HTTP 5xx responses during page fetch.
- Transient infrastructure exceptions during job execution.

The worker retries messages up to the configured retry budget. Retry attempts are tracked with an `x-retry-count` RabbitMQ header.

### Dead Letter Queue

Poison messages and messages that exceed the retry budget are rejected without requeueing and routed to the DLQ for investigation.

## Observability

- API and worker use structured JSON console logs.
- Logs include `jobId` scopes where job context is available.
- API and worker expose `/health`.
- Health checks cover PostgreSQL and RabbitMQ connectivity.

## Tests

The backend test project covers:

- URL normalization.
- Domain Link Ratio calculation.
- HTTP fetch retry behavior.
- BFS crawl behavior, including depth, max pages, duplicates, cycles, and broken pages.
- Crawl tree reconstruction.

Run tests with:

```bash
cd backend
dotnet test Crawler.sln
```

## Design Decisions & Trade-offs

### Job-level Messaging

I chose a single message per crawl job rather than distributing individual pages through the queue. This keeps the solution simpler and easier to reason about within the assignment time constraints.

### Sequential BFS

Pages are processed sequentially using BFS. I prioritized correctness, predictable traversal, idempotency, and simpler depth management over maximum throughput.

### Polling

The UI uses polling for job updates instead of SignalR or WebSockets to reduce complexity.

### Progress Tracking

The crawler reports processed page count rather than percentage completion because the total number of pages is not known in advance.

### Standard Libraries

HTML parsing and URL handling rely on `HttpClient`, `AngleSharp`, and `System.Uri` rather than custom parsing logic.

## What I Implemented First

I prioritized the core crawl flow and persistence model before building surrounding layers:

1. Database schema.
2. BFS crawling flow.
3. RabbitMQ integration.
4. API endpoints.
5. React UI.

## What I Cut

To stay within the time constraint, I intentionally excluded:

- SignalR / WebSockets.
- Distributed page-level crawling.
- Robots.txt support.
- Sitemap discovery.
- JavaScript-rendered pages.
- Advanced observability with OpenTelemetry, Prometheus, or Grafana.
- Client-side idempotency.

## What I Would Do Next

With additional time, I would add:

- Real-time updates using SignalR.
- Worker concurrency controls.
- Crawl cancellation support.
- Robots.txt support.
- OpenTelemetry tracing.
- Additional integration and end-to-end tests.

## Known Limitations

- Sequential crawling.
- Polling instead of push updates.
- No robots.txt support.
- No JavaScript rendering support.
- Progress is based on processed pages rather than percentage completion.
- The UI is intentionally minimal and optimized for clarity over visual design.
