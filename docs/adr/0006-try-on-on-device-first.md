# ADR 0006: Virtual try-on runs on the device first

- Status: Accepted
- Date: 2026-12-01

## Context
Try-on handles body images, which may be sensitive personal data under Egypt's data protection law (fully enforceable since 1 November 2026). A server-side generative approach needs always-on GPU capacity and may involve cross-border transfer. A browser prototype using MediaPipe pose tracking already works.

## Decision
Ship try-on as an opt-in, browser-based feature: pose landmarks drive a 2D garment overlay and a shoulder-width size estimate. Video never leaves the device; no raw images are stored. Meter try-on sessions for analytics and entitlements. Server-side generative try-on is deferred behind explicit gates: evidence that try-on drives sales, modelled unit economics with real GPU quotes, and a settled legal path for data transfer.

## Consequences
The overlay is a silhouette, not photorealistic, and size output is an estimate that needs per-store calibration. Position it as a preview, not a fit guarantee, until measured.
