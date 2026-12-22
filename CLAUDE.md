# .NET E-Shop

A shop with two front ends on one database: an MVC shop with the owner's management area, and a REST API with a React
shop. .NET 11, PostgreSQL 19 behind PgBouncer.

## Rules

- **Test first.** Every change of behaviour starts with a failing test, front end included.
- **Containers only.** Never use a local `dotnet`, `node`, `npm` or browser; a hook refuses them.
- The user's running shop is the Compose project `netcore-eshop`. Do not write to its database for a check; use
  `scripts/preview.sh`.
- Texts for users and comments are plain, short English. Comments say why, not what.

## Commands

| | |
|---|---|
| `scripts/check.sh` | All tests at once, about a minute. Run it before you call something done. |
| `scripts/check.sh OfferTests` | One .NET test class, while you work |
| `scripts/preview.sh up`, `down` | A separate shop with demo data for a look in the browser |
| `docker compose up -d --build` | Updates and starts the user's own shop, including migrations |

## Where to look

Read only what the task needs.

| Task | Read |
|---|---|
| Anything in `backend/`, `backend/tests/` or `frontend/` | The `CLAUDE.md` there; it loads by itself |
| Why something is built the way it is | The matching section of `architecture.md` (`grep '^#' architecture.md`) |
| Settings, API, running it | `README.md` |
| What is still to do | `TODO.md` |

When a change makes one of these files wrong, correct it in the same change.
