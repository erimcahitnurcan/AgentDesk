# AgentDesk

AI task management agent. Portfolio project, built phase by phase.

## Layout
- `backend/` – ASP.NET Core Web API (.NET 10, LTS), EF Core + SQLite, xUnit tests. Solution: `backend/AgentDesk.slnx`.
- `frontend/` – Next.js 16 (App Router, TypeScript, Tailwind v4). See `frontend/AGENTS.md`.
- UI target: Plane-style workspace (left nav, Kanban/list of work items, right-side AI assistant panel).

## Commands
- API: `cd backend; dotnet run --project src/AgentDesk.Api --launch-profile http` → http://localhost:5080
- Tests: `cd backend; dotnet test`
- Web: `cd frontend; npm run dev` → http://localhost:3000; `npm run lint`; `npm run build`

## Rules
- Pin Microsoft.* / EF Core NuGet packages to **10.0.x** (nuget.org's latest is .NET 11, which does not build on net10.0).
- Never put secrets in source or `NEXT_PUBLIC_*`. Anthropic key: User Secrets (`Anthropic:ApiKey`) or env `Anthropic__ApiKey`. Only the backend calls Claude.
- AI defaults to `Ai:Mode = Mock`; tests must never call the real API.
- AI may only *propose* task actions; a user approval endpoint applies them, and every change is audit-logged.
- One phase at a time; each phase ends with a verification checklist and a push.
