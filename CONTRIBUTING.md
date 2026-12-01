# Contributing

This is a very small team, so the process is light but not optional.

## Workflow
1. Work on `main` and push directly: the team is tiny and speed matters right now.
2. Before every push run `dotnet test` (and `npm run build` if `web/` changed). After the push, check the **Actions** tab. A red build is fixed before any new work starts.
3. Never `git push --force` on `main`. Commit messages follow Conventional Commits: `feat(inventory): ...`, `fix(identity): ...`, `docs: ...`, `chore: ...`.
4. When the first real merchant goes live, switch to short-lived branches and pull requests with CI as a required check, so a broken change can never reach a customer.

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
