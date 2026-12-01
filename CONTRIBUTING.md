# Contributing

This is a very small team, so the process is light but not optional.

## Workflow
1. Branch from `main`: `feature/<topic>`, `fix/<topic>` or `chore/<topic>`.
2. Keep changes small and focused.
3. Open a pull request even when working alone: it triggers CI and leaves a history. **CI must be green to merge.** An approval is not required while there is one developer; use the checklist in the template as a self-review, and ask Claude to review the diff for anything risky (migrations, auth, tenancy).
4. Squash merge. Commit messages follow Conventional Commits: `feat(catalog): ...`, `fix(identity): ...`, `docs: ...`, `chore: ...`.

## Local setup
```powershell
dotnet user-secrets set "Jwt:SigningKey" "<random 48+ bytes>" --project src/Platform.Api
dotnet user-secrets set "ConnectionStrings:Platform" "Server=.;Database=FashionPlatform;Trusted_Connection=True;TrustServerCertificate=True" --project src/Platform.Api
dotnet ef database update --project src/Platform.Api
dotnet run --project src/Platform.Api
dotnet test    # uses FashionPlatform_Tests; the database name must contain "Test" because it is wiped
cd web; npm install; npm run dev
```

## Definition of done
- Behaviour is covered by tests, including unhappy paths (validation, permission denied, other tenant).
- Every tenant-owned table: `TenantId`, `ITenantOwned`, composite foreign key to its parent, and an HTTP-level isolation test.
- Every endpoint: a permission requirement, validation, consistent problem responses, cursor paging for lists.
- Database changes: one new migration per change; never edit an applied or merged migration; review the SQL with `dotnet ef migrations script`.
- No secrets or personal data in code, logs or fixtures.
- Money is integer minor units plus currency; timestamps are UTC.
- Docs and ADRs updated when a decision changes; `CLAUDE.md` "Current focus" updated at the end of a session.
