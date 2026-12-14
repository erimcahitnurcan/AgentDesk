# AgentDesk – AI Task Management Agent

Task management app with a Claude-powered assistant that proposes task actions
(create, update, reprioritize) which the user approves before they are applied.

## Tech stack
- **Backend:** ASP.NET Core Web API (.NET 10), EF Core + SQLite
- **Frontend:** Next.js (TypeScript, Tailwind CSS)
- **AI:** Anthropic Claude API, with a mock mode for local development
- **Tests:** xUnit, GitHub Actions CI

## Roadmap
- [x] Phase 1 – Project setup, health endpoint, CORS, CI
- [x] Phase 2 – Task domain model, EF Core + SQLite, CRUD API
- [x] Phase 3 – Filtering by status/priority/due date, search, sorting + tests
- [x] Phase 4 – Dashboard UI (sidebar, Kanban/list, filters)
- [ ] Phase 5 – AI assistant panel (mock mode, then Claude)
- [ ] Phase 6 – AI action proposals with user approval, audit log
- [ ] Phase 7 – Polish, docs, demo

## Getting started (Windows / PowerShell)

Prerequisites: .NET 10 SDK, Node.js 20.9+.

### Backend
```powershell
cd backend
dotnet tool restore
dotnet test
dotnet run --project src/AgentDesk.Api --launch-profile http
```
API: http://localhost:5080 · Health: http://localhost:5080/api/health

### Frontend
```powershell
cd frontend
npm install
Copy-Item .env.example .env.local
npm run dev
```
App: http://localhost:3000

Frontend checks: `npm run lint`, `npm test` (Vitest unit tests), `npm run build`.

### Dashboard features
- Kanban board with Backlog / To do / In progress / Done / Cancelled columns; drag a card to change its status
- List view with status column
- Filters: priority, status (list view), overdue, debounced search; sorting by newest, last updated, due date, priority or title
- Create, edit and delete work items in a dialog (delete asks for confirmation); validation errors from the API are shown inline
- API and AI-mode status in the sidebar; a clear error with Retry when the API is unreachable

In VS Code you can also run the task **dev: all** (Terminal → Run Task) to start both.

## API

| Method | Route | Description |
|---|---|---|
| GET | `/api/health` | Service status and AI mode |
| GET | `/api/tasks?page=1&pageSize=50` | Paged task list (`pageSize` max 100) |
| GET | `/api/tasks/{id}` | Single task |
| POST | `/api/tasks` | Create a task (`201` + `Location`) |
| PUT | `/api/tasks/{id}` | Replace a task's editable fields (omitted optional fields are cleared) |
| DELETE | `/api/tasks/{id}` | Delete a task (`204`) |

Task fields: `title` (required, ≤ 200), `description` (≤ 4000), `status`
(`Backlog` · `Todo` · `InProgress` · `Done` · `Cancelled`), `priority`
(`None` · `Low` · `Medium` · `High` · `Urgent`), `dueDate` (`YYYY-MM-DD`).
### Filtering, search and sorting (`GET /api/tasks`)

| Parameter | Example | Notes |
|---|---|---|
| `status` | `status=Todo&status=InProgress` | Repeat for OR |
| `priority` | `priority=High&priority=Urgent` | Repeat for OR |
| `dueFrom`, `dueTo` | `dueFrom=2026-12-01&dueTo=2026-12-31` | Inclusive; tasks without a due date are excluded |
| `overdue` | `overdue=true` | Past due and not `Done`/`Cancelled` |
| `search` | `search=redesign` | Title + description, case-insensitive, ≤ 100 chars |
| `sortBy` | `CreatedAt` (default) · `UpdatedAt` · `DueDate` · `Priority` · `Title` | Due date: tasks without one go last |
| `sortDir` | `Desc` (default) · `Asc` | |

Different filters combine with AND. Unknown values return `400`.

Errors use RFC 7807 Problem Details. Example requests: `backend/src/AgentDesk.Api/AgentDesk.Api.http`.

In Development the SQLite database (`agentdesk.db`) is created and migrated automatically on startup.

## Secrets
API keys are **never** stored in source code. Locally they live in .NET User Secrets;
in other environments, use the `Anthropic__ApiKey` environment variable.
The app runs in `Mock` AI mode by default and needs no key.
