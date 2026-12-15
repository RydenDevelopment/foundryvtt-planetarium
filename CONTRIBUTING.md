# Contributing

Thanks for your interest in FoundryVTT Planetarium. This guide covers how work is organised:
the development setup, branches, commits, pull requests and releases. Installing Planetarium as a
user is covered in [INSTALLATION.md](INSTALLATION.md).

## Development setup

You need Git, [Docker](https://docs.docker.com/get-docker/) with Docker Compose, and the
[.NET SDK](https://dotnet.microsoft.com/download) 10.0.

```bash
git clone https://github.com/RydenDevelopment/foundryvtt-planetarium.git
cd foundryvtt-planetarium
dotnet tool restore
```

### Run the full stack from source

The same stack users run, with the Planetarium image built from your checkout:

```bash
cd deploy
docker compose -f compose.yaml -f compose.build.yaml up -d --build
```

Open <http://localhost:31000>.

### Run the app on your machine

MySQL runs in Docker from `compose.dev.yaml`, Planetarium runs with `dotnet run`.

```bash
cp .env.example .env                       # Linux / macOS
Copy-Item .env.example .env                # Windows PowerShell
docker compose -f compose.dev.yaml up -d   # MySQL on 127.0.0.1:3306
dotnet run --project src/Planetarium.Web   # http://localhost:5119
```

`appsettings.Development.json` connects with user `planetarium` and password `planetarium-dev`,
the defaults in `.env.example`. Connect any MySQL client to `127.0.0.1:3306` to look at the data.

| `.env` variable | Default | Meaning |
|---|---|---|
| `MYSQL_ROOT_PASSWORD` | `change-me-root` | MySQL root password |
| `MYSQL_DATABASE` | `planetarium` | Database name |
| `MYSQL_USER` / `MYSQL_PASSWORD` | `planetarium_migrator` / `planetarium-dev` | Owns the database; applies the migrations |
| `MYSQL_APP_PASSWORD` | `planetarium-app-dev` | Password of `planetarium_app`, the user the app runs as (rows only, no schema changes) |
| `MYSQL_PORT` | `3306` | Port on `127.0.0.1`. Use `3307` if another MySQL runs, and change the connection string to match. |
| `STORAGE_PROVIDER`, `STORAGE_QUERYMODE` | `MySql`, `Sql` | For the `app` profile container |

To run the app as a container next to this MySQL instead:
`docker compose -f compose.dev.yaml --profile app up -d --build` (port 31000, so not together with
the full stack).

Without MySQL, use SQLite (the file is created in `src/Planetarium.Web/data/`):

```bash
Storage__Provider=Sqlite dotnet run --project src/Planetarium.Web
```
```powershell
$env:Storage__Provider = "Sqlite"; dotnet run --project src/Planetarium.Web
```

### Foundry test stack

[`deploy/testing/`](deploy/testing/README.md) runs Foundry servers by hand, for testing Planetarium
against real instances. Start the full stack first: the test stack joins its `foundry` network.

### Tests

```bash
dotnet test
```

This runs the repository tests on in-memory SQLite, in both query modes. The MySQL tests are
skipped unless `PLANETARIUM_TEST_MYSQL` points at a MySQL user that may create and drop databases
(each test uses its own `planetarium_test_*` database):

```bash
PLANETARIUM_TEST_MYSQL="server=localhost;port=3306;user=root;password=YOUR_ROOT_PASSWORD" dotnet test
```
```powershell
$env:PLANETARIUM_TEST_MYSQL = "server=localhost;port=3306;user=root;password=YOUR_ROOT_PASSWORD"; dotnet test
```

### Schema changes

Migrations are kept separately for MySQL and SQLite. After changing the model, add one for each and
refresh the scripts in `course-project/sql/`:

```bash
dotnet ef migrations add <Name> --project src/Planetarium.Data --context MySqlPlanetariumDbContext --output-dir Migrations/MySql
dotnet ef migrations add <Name> --project src/Planetarium.Data --context SqlitePlanetariumDbContext --output-dir Migrations/Sqlite
```

[course-project/COURSE-NOTES.md](course-project/COURSE-NOTES.md) explains where each SQL query lives and how to run it by hand.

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
- Both query modes are implemented: `Sql` and `Linq` (see [course-project/COURSE-NOTES.md](course-project/COURSE-NOTES.md)).
- Schema changes have a migration for **both** MySQL and SQLite, and `course-project/sql/` is refreshed.
- The shared repository tests pass; run them against MySQL as well (see [Tests](#tests)).

## Releases

- Versions follow [Semantic Versioning](https://semver.org/). `0.x` until the MVP is complete; v1.0.0 is the first full release.
- Steps: create `release/x.y.z` from `develop` → PR into `main` → tag `vX.Y.Z` on `main` →
  merge `main` back into `develop`.
- Pushing the tag runs [publish-image](.github/workflows/publish-image.yml), which builds the image
  for `linux/amd64` and `linux/arm64` and publishes `ghcr.io/rydendevelopment/foundryvtt-planetarium`
  as `X.Y.Z`, `X.Y` and `latest` (pre-release tags like `v1.0.0-rc.1` don't move `latest`).
  The workflow can also be run by hand from the Actions tab; that publishes a `sha-<commit>` tag only.
