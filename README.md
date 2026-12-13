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
- [ ] Phase 2 – Task domain model, EF Core + SQLite, CRUD API
- [ ] Phase 3 – Priority, status, due dates, filtering + tests
- [ ] Phase 4 – Dashboard UI (sidebar, Kanban/list, filters)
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

In VS Code you can also run the task **dev: all** (Terminal → Run Task) to start both.

## Secrets
API keys are **never** stored in source code. Locally they live in .NET User Secrets;
in other environments, use the `Anthropic__ApiKey` environment variable.
The app runs in `Mock` AI mode by default and needs no key.
