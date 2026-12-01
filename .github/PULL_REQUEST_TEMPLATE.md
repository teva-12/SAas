## What and why
<!-- One paragraph: the problem, the change, and the user or business reason. -->

## How it was tested
<!-- Commands run, scenarios tried, screenshots for UI. -->

## Checklist
- [ ] `dotnet build` and `dotnet test` pass locally; CI is green
- [ ] New tenant-owned data: implements `ITenantOwned`, uses a composite `(TenantId, Id)` foreign key, and has an HTTP-level isolation test (another tenant gets 404/403)
- [ ] New endpoint: has a permission requirement, input validation, and a test for the unauthorised case
- [ ] Database change: one new migration (no edits to applied migrations), SQL reviewed with `dotnet ef migrations script`
- [ ] No secrets, tokens or personal data in code, logs or test fixtures
- [ ] Docs updated (README, ADR or API notes) where behaviour or decisions changed
- [ ] Money is handled as integer minor units; timestamps are UTC

## Risks and rollback
<!-- What could go wrong, and how to undo it. -->
