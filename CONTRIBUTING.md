# Contributing

Thanks for your interest in FoundryVTT Planetarium. This guide covers how work is organised:
branches, commits, pull requests and releases. Setup is in [INSTALLATION.md](INSTALLATION.md).

## Branches (Git Flow)

| Branch | Purpose | Branches from | Merges into |
|---|---|---|---|
| `main` | Released code only | | |
| `develop` | Integration branch, default on GitHub | `main` | `main` (via a release) |
| `feature/<short-name>` | One feature or increment | `develop` | `develop` |
| `bugfix/<short-name>` | A fix for unreleased code | `develop` | `develop` |
| `release/x.y.z` | Preparing a release | `develop` | `main` and `develop` |
| `hotfix/<short-name>` | An urgent fix for a release | `main` | `main` and `develop` |

Never commit directly to `main` or `develop`.

## Commits: small and logical

Split each feature into small commits, **one per logical step**, in the order you build it:
the foundation first, then each step that builds on it.

Example: a feature to add a System (Foundry instance) from the UI might be four commits:

```
feat(web): add instance form
feat(web): validate instance form input
feat(web): save new instances through the repository
feat(web): show saved instances in the list
```

Not one commit for the whole feature, and not one commit per file.

- A logical step may touch several files. It should do one thing you can describe in one sentence.
- Every commit builds and passes the tests, so work can stop safely after any of them.
- Keep unrelated changes (a refactor, a formatting fix, a feature) in separate commits.

## Commit messages

We use [Conventional Commits](https://www.conventionalcommits.org/):

```
type(scope): summary

Optional body: why the change was made, if that isn't obvious.
```

- **Summary**: imperative ("add", not "added"), lower case, no full stop, about 72 characters max.
- **Types**: `feat` (new feature), `fix` (bug fix), `docs`, `test`, `refactor`, `chore`,
  `ci`, `build`, `perf`, `style`.
- **Scopes**: `core`, `data`, `web`, `docker`, `ci`, `docs`. Leave it out for repo-wide changes.

Commits before December 2026 use plain messages; the convention applies from then on.

## Pull requests

- Every branch goes in through a pull request into `develop` (releases and hotfixes into `main`).
- The PR title follows the Conventional Commits format, e.g. `feat(web): add instances view`.
- Fill in the PR template: what changed, why, how it was tested, and the checklist.
- PRs are merged with a **merge commit** (not squash), so the logical commits stay in the history.
- The maintainer reviews and merges every PR.

### Checklist for changes to the data layer
- Both query modes are implemented: `RawSql` and `Linq` (see [docs/COURSE-NOTES.md](docs/COURSE-NOTES.md)).
- Schema changes have a migration for **both** MySQL and SQLite, and `docs/sql/` is refreshed.
- The shared repository tests pass; run them against MySQL as well (see INSTALLATION.md).

## Releases

- Versions follow [Semantic Versioning](https://semver.org/). `0.x` until the MVP is complete; v1.0.0 is the first full release.
- Steps: create `release/x.y.z` from `develop` → PR into `main` → tag `vX.Y.Z` on `main` →
  merge `main` back into `develop`.
