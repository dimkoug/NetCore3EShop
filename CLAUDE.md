# .NET E-Shop

A shop with two front ends on one database: an MVC shop with the owner's management area, and a REST API with a React
shop. .NET 11, PostgreSQL 19 behind PgBouncer. Both front ends are being replaced by one React app: see "What is going
on now" in `CONTEXT.md`.

## Rules

- **Test first.** Every change of behaviour starts with a failing test, front end included.
- **Containers only.** Never use a local `dotnet`, `node`, `npm` or browser; a hook refuses them.
- The user's running shop is the Compose project `netcore-eshop`. Do not write to its database for a check; use
  `scripts/preview.sh`.
- Never read `.env` and never print the configuration of containers: both contain passwords.
- Commit, push and rebuild the user's shop only when asked.
- Texts for users and comments are plain, short English. Comments say why, not what.

## Commands

| | |
|---|---|
| `scripts/check.sh` | All tests at once, about a minute. Run it before you call something done. |
| `scripts/check.sh OfferTests` | One .NET test class, while you work |
| `scripts/preview.sh up`, `down` | A separate shop with demo data for a look in the browser |
| `docker compose up -d --build` | Updates and starts the user's own shop, including migrations |

## Where to look

`CONTEXT.md` and `architecture.md` are the context of every task: read both before you start, and work by what they say. Read
the rest only when the task needs it.

| Task | Read |
|---|---|
| Adding or changing anything | The skill `change-the-shop`: the steps from the test to the commit |
| What the shop does, what a word means | `CONTEXT.md` |
| Earlier decisions and lessons | `MEMORY.md`; add to it when you learn something that the code does not show |
| Anything in `backend/`, `backend/tests/` or `frontend/` | The `CLAUDE.md` there; it loads by itself |
| How the parts work together and why | `architecture.md` |
| Settings, API, running it | `README.md` |
| What is still to do | `TODO.md` |

When a change makes one of these files wrong, correct it in the same change.
