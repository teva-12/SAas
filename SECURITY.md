# Security policy

## Reporting a vulnerability
Please do **not** open a public issue. Use GitHub's private reporting: open the repository's **Security** tab, then **Report a vulnerability**. Include steps to reproduce and the impact. We aim to acknowledge reports within 3 business days.

## What we treat as critical
- Any way for one tenant (store) to read or change another tenant's data
- Authentication or authorisation bypass, token theft or reuse
- Exposure of shopper personal data, including try-on camera images

## Supported versions
The project is pre-release: only the `main` branch is supported.

## Our commitments in code
Tenant isolation is enforced in the database (composite keys), in the data layer (query filters and write guards) and verified by HTTP-level tests in CI. Passwords are stored only as adaptive hashes; refresh tokens only as hashes. Secrets live in user-secrets or the deployment secret store, never in the repository.
