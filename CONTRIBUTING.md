# Contributing

## Workflow
1. Create a short-lived branch from `main`: `feature/<topic>`, `fix/<topic>` or `chore/<topic>`.
2. Keep changes small and focused. One concern per pull request.
3. Open a pull request using the template. CI must be green and one owner must approve before merging (squash merge).
4. Commit messages follow Conventional Commits: `feat(catalog): add variant pricing`, `fix(identity): ...`, `docs: ...`, `chore: ...`.

## Local setup
```powershell
# API
dotnet user-secrets set "Jwt:SigningKey" "<random 48+ bytes>" --project src/Platform.Api
dotnet user-secrets set "ConnectionStrings:Platform" "Server=.;Database=FashionPlatform;Trusted_Connection=True;TrustServerCertificate=True" --project src/Platform.Api
dotnet ef database update --project src/Platform.Api
dotnet run --project src/Platform.Api
# Tests (use a database whose name contains "Test"; it is wiped on every run)
dotnet test
# Web
cd web; npm install; npm run dev
```

## Definition of done
- Behaviour is covered by tests, including the **unhappy paths** (validation, permission denied, other tenant).
- Every tenant-owned table: `TenantId`, `ITenantOwned`, composite foreign key to its parent, and an HTTP-level isolation test.
- Every endpoint: permission requirement, validation, consistent problem responses, no unbounded lists (use cursor paging).
- Database changes: exactly one new migration per change; never edit a migration that has been applied or merged. Review the SQL with `dotnet ef migrations script`.
- No secrets or personal data in code, logs or fixtures.
- Money is an integer in minor units with a currency code; timestamps are UTC.
- Docs and ADRs updated when a decision changes.

## Decisions
Significant technical decisions are recorded as Architecture Decision Records in `docs/adr`. Propose a new one in the same pull request as the change.
