<!-- Title: Conventional Commits format, e.g. "feat(web): add instances view" -->

## Summary
<!-- What does this PR do, and why? -->

## Changes
<!-- The logical steps, roughly one line per commit -->
-

## How it was tested
<!-- Commands run, what you checked by hand -->
- [ ] `dotnet test` passes
- [ ] MySQL tests pass (`PLANETARIUM_TEST_MYSQL` set), if the data layer changed

## Checklist
- [ ] Commits are small, logical steps with Conventional Commits messages
- [ ] Data layer: both `RawSql` and `Linq` implemented, migrations for both MySQL and SQLite
- [ ] README (features) and INSTALLATION.md (setup, config) updated if affected
- [ ] PROGRESS.md updated
- [ ] No secrets, `.env` files or local databases committed
