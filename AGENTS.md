## Agent skills

### Issue tracker

Issues and specifications live in GitHub Issues for `nb-99/fh6-hud`; use the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Use the default triage labels: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, and `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

This is a single-context repository. Read root `CONTEXT.md` and relevant ADRs under `docs/adr/` when present. See `docs/agents/domain.md`.

### Review feedback

Fix review findings only when they are valid and we expect to hit them in real FH6 play. Decline edge cases and unrealistic inputs with a short reply, and don't build coverage for them. See `docs/agents/review-feedback.md`.
