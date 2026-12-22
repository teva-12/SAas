# Project brief for AI assistants

Read this first. It is the project's memory: assistants do not remember earlier conversations.

## What we are building
A multi-tenant SaaS for fashion merchants, Egypt first and Arabic-first: online store, catalogue, inventory, orders, and a browser-based virtual try-on. Business model and gates: see the Business Model document and `docs/ROADMAP.md`.

## Team
- **Teva**: founder and product owner. Runs commands, merges, decides scope.
- **Seif**: business. Merchant conversations, pricing tests, partners, pilot recruitment.
- **Claude**: senior full-stack and AI engineer. Designs, writes code and tests, reviews, documents. Cannot run code unless a tool for it is available, so never claim something works until the owner has run it or CI is green.

## Stack
ASP.NET Core 10 (minimal APIs), EF Core 10, SQL Server; React 18 + Vite in `web/`; MediaPipe pose tracking in the browser. CI: GitHub Actions with a SQL Server service container.

## Current state
See `docs/architecture.md` (module status) and `docs/ROADMAP.md` (milestones, M1 backlog in order). Update the "Current focus" line below at the end of every work session.

**Current focus:** M2 pilot readiness. Done: camera consent, legal templates, health probes, Docker/Caddy stack (ADR 0010), team management with roles and an audit log (ADR 0011). Next: Arabic dashboard, domain management with DNS verification, httpOnly refresh cookie, email delivery (password reset, notices), then the pilot checklist in `docs/DEPLOYMENT.md`.

## Demo
See `docs/DEMO.md`: `dotnet run --project src/Platform.Api -- seed-demo` creates three fictional stores; storefronts run at `http://<slug>.localhost:5173` (`*.localhost` is a secure context, so the camera works).

## Environment (owner's machine)
Windows, Developer PowerShell. SQL Server on `.` with Windows auth. Databases: `FashionPlatform` (dev) and `FashionPlatform_Tests` (wiped by tests; never point tests elsewhere). Secrets via `dotnet user-secrets` (`Jwt:SigningKey`, `ConnectionStrings:Platform`). Dev API: `http://localhost:51520`. Web: `http://localhost:5173`.

## Commands
```powershell
dotnet build
dotnet test
dotnet ef migrations add <Name> --project src/Platform.Api
dotnet ef database update --project src/Platform.Api
dotnet run --project src/Platform.Api
cd web; npm install; npm run dev
```

## Workflow
Small team: work on `main` and push directly. Run `dotnet test` before every push, check the Actions tab after, and fix a red build before any new work. Never force-push `main`. Move to branches and pull requests when the first real merchant goes live.

## Non-negotiable rules
1. Tenant isolation: `ITenantOwned`, composite `(TenantId, Id)` foreign keys, HTTP-level isolation test for every new endpoint family (ADR 0002).
2. Money is integer minor units plus currency (ADR 0003). Timestamps are UTC.
3. Every endpoint has a permission, validation and an unhappy-path test.
4. One new migration per change; never edit an applied migration. Warn before any destructive command (database drop, force push).
5. No secrets or personal data in code, logs or fixtures. Camera images never leave the device (ADR 0006).
6. Do not build on unverified code: ask for the `dotnet test` result before starting the next module.

## How to work
- Small, shippable increments; tests in the same change; docs and ADRs updated when a decision changes.
- Chat language is Egyptian Arabic; code, comments, commit messages and docs are in English.
- Be explicit about assumptions, limits and what has not been run.

## Known gaps
Staff invitations and role assignment, email verification, password reset, MFA for operators, audit log, platform-operator access, custom-domain verification and TLS, Redis cache, OpenAPI document, uploads and object storage, payment and courier adapters, billing and entitlements.
