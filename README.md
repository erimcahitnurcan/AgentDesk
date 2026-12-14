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
- [x] Phase 5 – AI assistant panel (mock mode + Claude with read-only tools)
- [x] Phase 6 – AI action proposals with user approval, audit log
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
- **AI assistant panel** (toolbar → *AI assistant*): ask about your work items in English or Turkish; task keys in replies (`AD-12`) open the task
- **AI proposals**: ask the assistant to create, change or delete a work item; it shows an approval card with the exact change (current → proposed) and nothing happens until you click *Approve*
- **Activity** page: the audit log of every change, by you or by an approved AI proposal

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
| POST | `/api/assistant/chat` | Ask the AI assistant (rate-limited; can only *propose* changes) |
| GET | `/api/proposals?state=Pending` | AI proposals in a state (`Pending` · `Approved` · `Rejected` · `Stale`) |
| GET | `/api/proposals/{id}` | Single proposal, with the task's current values |
| POST | `/api/proposals/{id}/approve` | Apply a pending proposal (JSON body `{}`; `409` if already decided or the task changed) |
| POST | `/api/proposals/{id}/reject` | Reject a pending proposal (JSON body `{}`) |
| GET | `/api/audit?page=1&pageSize=50` | Audit log, newest first (optional `taskId`) |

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

## AI assistant

`POST /api/assistant/chat` takes the conversation (the server keeps no chat state):

```json
{ "messages": [ { "role": "user", "content": "Which tasks are overdue?" } ] }
```

and returns `{ "reply": "...", "mode": "Mock", "referencedTaskIds": [10], "proposals": [] }`.
Limits: 1–20 messages, each ≤ 2000 characters, the last one from the user;
`Ai:RequestsPerMinute` (default 20) per client IP, then `429`.

| `Ai:Mode` | What answers | Needs a key |
|---|---|---|
| `Mock` (default) | Rule-based answers from your real tasks (overdue, urgent, due this week, in progress, summary) and proposals for simple commands (`Create a task called …`, `Mark AD-3 as done`, `Set AD-3 priority to high`, `Delete AD-3`, `Yeni görev: …`) | No |
| `Anthropic` | Claude (`Ai:Model`, default `claude-opus-5-5`) via the official Anthropic .NET SDK, using tools to look tasks up | Yes |

**Using Claude locally** (the key stays on your machine and only the backend sees it):

```powershell
cd backend/src/AgentDesk.Api
dotnet user-secrets set "Anthropic:ApiKey" "<your key>"
$env:Ai__Mode = "Anthropic"; dotnet run --launch-profile http
```

If `Ai:Mode` is `Anthropic` and no key is set, the API refuses to start with a clear message.

**Security model.** Prompt instructions are not a security boundary, so the limits are enforced in code:
- Claude gets read tools (`search_tasks`, `get_board_stats`) and **propose** tools (`propose_create_task`,
  `propose_update_task`, `propose_delete_task`). No tool changes a task: a proposal is stored as *Pending* and is
  applied only by `POST /api/proposals/{id}/approve`, which the user triggers. Every tool input is validated in code.
- The approval card shows the real current values from the database next to the stored proposed values,
  not the model's description of the change.
- At most 5 proposals per message and 50 pending in total. A proposal is applied at most once, in one transaction
  with its audit entry. If the task changed after the proposal was made, approving it fails with `409` and the
  proposal becomes *Stale*.
- Approve/reject require a JSON body, so a cross-site HTML form can't trigger them.
- No outbound channel: no web/email tools, and the UI renders replies as plain text (no HTML, markdown,
  images or links), so injected text in a task title can't exfiltrate data.
- Bounded cost: at most 6 tool rounds and `Ai:MaxTokens` per response, plus the per-IP rate limit.
- Provider errors are logged on the server; the client only gets a generic `503`.
- Refusals: requests use the API's server-side refusal fallback, and a remaining refusal gets a polite reply.

## Audit log

Every create, update and delete of a work item writes an audit entry in the same transaction:
who made it (`User` or `AiProposal` with the proposal id), when, and the changed fields with their old and
new values. Entries keep the task title, so history survives deleting the task. The log is read-only:
the API has no endpoint to change or delete entries. An update that changes nothing writes no entry.
