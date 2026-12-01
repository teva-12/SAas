# ADR 0007: Test strategy

- Status: Accepted
- Date: 2026-12-01

## Context
Provider behaviour (unique indexes, filtered indexes, rowversion, composite keys) differs between in-memory fakes and SQL Server, and isolation bugs live in those differences.

## Decision
Fast unit tests cover pure logic. Integration tests boot the real API in-process with `WebApplicationFactory` against a real SQL Server database that is migrated fresh each run. The fixture refuses to wipe any database whose name does not contain `Test`. Every endpoint family gets an isolation test and a permission test. CI runs the same suite against a SQL Server service container.

## Consequences
Slower than in-memory tests (seconds, not milliseconds) but catches real defects. Developers need a local SQL Server or Docker.
