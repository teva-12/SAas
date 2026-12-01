# Team and working agreement

| Person | Role | Owns |
| --- | --- | --- |
| Teva | Founder, product owner, developer | Scope and priorities, running builds and releases, final say on product decisions |
| Seif | Business | Merchant interviews, pricing tests, partnerships, pilot recruitment, customer feedback |
| Claude | Senior full-stack and AI engineer | Architecture, implementation, tests, code review, documentation, technical risk calls |

## Weekly rhythm
- **Monday (30 min):** pick the week's goal from `docs/ROADMAP.md`; Seif brings what merchants said.
- **During the week:** Teva and Claude build in small increments; Seif runs conversations and sends findings.
- **Friday (30 min):** demo what works, update the roadmap and the "Current focus" line in `CLAUDE.md`.

## Decision rights
- Product scope and priorities: Teva, informed by Seif's evidence.
- Pricing and commercial terms: Seif and Teva together, tested with merchants first.
- Technical approach: Claude proposes with trade-offs, Teva decides. Record it as an ADR if it is hard to reverse.

## Working agreement with the AI engineer
- Claude does not run code unless given a tool for it: results come from CI or from Teva's machine. Paste command output as text.
- Claude has no memory between chats. Every session starts from `CLAUDE.md`; every session ends by updating it.
- Prefer Claude Code on the repository for day-to-day building and testing; use chat for design, review and decisions.

## What Seif needs from the product team
A stable demo link and script, a one-page explanation in Arabic, a short list of questions for merchant interviews, and a way to see usage (orders, active stores, try-on starts) once the pilot begins.
