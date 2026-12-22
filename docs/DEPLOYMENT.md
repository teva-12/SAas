# Deployment and operations

How to run the platform on one server for staging and the first pilot, and what must be true before real merchants and shoppers use it.

## What you need
- A Linux server (2 vCPU and 4 GB RAM is enough for a pilot) with Docker and Docker Compose.
- A domain you control, for example `example.com`.
- Ports 80 and 443 open to the internet. Nothing else.

## DNS
| Record | Value | Purpose |
| --- | --- | --- |
| `A  example.com` | server IP | dashboard (`/admin`) and the platform itself |
| `A  *.example.com` | server IP | one address per store: `nile-atelier.example.com` |
| `A  edge.example.com` | server IP | the target merchants point their own domain at |

A merchant's own domain (`shop.theirbrand.com`) is a `CNAME` to `edge.example.com`. Until the domain screen exists, an operator verifies the domain and sets its status to Active in `TenantDomains`; only then does the edge request a certificate for it.

## First deploy
```bash
git clone https://github.com/teva-12/SAas.git && cd SAas
cp .env.example .env            # fill in every value; generate secrets with: openssl rand -base64 48
docker compose -f docker-compose.staging.yml up -d --build
docker compose -f docker-compose.staging.yml ps
```
The `migrate` job creates and updates the database, then the API starts, then the edge. Open `https://example.com/health/ready` (expect `{"status":"ready"}`), then `https://example.com/admin` and create the first account. The first visit to a new store address is a little slow while its certificate is issued.

## Updating
```bash
git pull
docker compose -f docker-compose.staging.yml up -d --build
```
Migrations run automatically before the new API starts. To go back, check out the previous tag and run the same command. The schema is not rolled back, so every migration must work with the previous release too: add columns and tables first, remove old ones in a later release.

## Backups and restore (do not skip the drill)
```bash
./ops/backup.sh      # writes backups/FashionPlatform-<time>.bak
```
Schedule it nightly (`0 2 * * * cd /srv/SAas && ./ops/backup.sh >> backup.log 2>&1`) and copy the files off the server. **Once a month, restore the latest backup into a scratch database and open the app against it.** A backup you have never restored is a guess. Restore outline: copy the `.bak` into the db container, `RESTORE DATABASE ... WITH REPLACE` into a new database, point a copy of the stack at it, check orders and stock.

## Monitoring
- An external uptime monitor on `https://example.com/health/ready`, alerting by email or Telegram when it fails twice in a row.
- Logs: `docker compose -f docker-compose.staging.yml logs -f api`. Each request has an `X-Request-Id`: ask a customer or merchant for the id shown in a failed response and search the logs for it.
- Disk space on the server (the database volume grows) and certificate expiry warnings arriving at `ACME_EMAIL`.
- Next: an error-tracking service (for example Sentry) wired to the API and the React app.

## Secrets
Only in `.env` on the server (permissions `600`) or a secrets manager. Rotating `JWT_SIGNING_KEY` signs everyone out, which is acceptable. Never put secrets in the repository, in CI logs or in screenshots.

## Before real merchants and shoppers (checklist)
Compliance (Egypt's data protection law is fully enforceable since 1 November 2026; confirm every point with an Egyptian lawyer):
- [ ] Legal review of the privacy and terms templates, and a data processing agreement between the platform and each merchant.
- [ ] Check licensing or permit duties with the Personal Data Protection Centre for the platform as processor.
- [ ] Decide hosting location. Hosting outside Egypt may count as a cross-border transfer. Try-on video never leaves the shopper's device by design.
- [ ] A written breach procedure and a way to answer access and deletion requests per merchant.
- [ ] Retention rules (how long orders and customer data are kept) agreed and implemented.

Product and security:
- [ ] Move the dashboard refresh token from session storage to an httpOnly cookie.
- [ ] Email or SMS delivery for password reset and order notices; email verification.
- [ ] Staff invitations and role assignment; audit log of sign-ins and permission changes.
- [ ] Domain management screen with DNS verification.
- [ ] Arabic dashboard.
- [ ] Load test of checkout, and an external security review (including tenant-isolation attempts) before opening signups.
- [ ] Turn the report-only Content Security Policy into an enforced one after checking all pages in the browser console.

## Moving past one server
Move SQL Server to a managed database with automated backups and point-in-time restore, run two or more API instances behind the same edge, and add a cache for host-to-store lookups. The architecture already allows this: the API keeps no state in memory.
