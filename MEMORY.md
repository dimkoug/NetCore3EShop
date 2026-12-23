# Memory

Decisions and lessons that the code does not show. Newest first. Add an entry when a choice would surprise the next
reader, or when something took long to find out. Say what was decided and why, in a few lines. No passwords, no names
of customers, nothing that `git log` or `architecture.md` already tells.

## Decisions

- **2026-12-22, React for everything.** Customers and owners get one React app with the management area at `/manage`.
  One way to build pages is easier to keep than two. The management area is loaded only for owners, but the protection
  is the role check in the API.
- **2026-12-22, Tailwind CSS only**, with a new design and components of our own. No Bootstrap, no component library.
- **2026-12-22, a password for every step of two-step sign-in.** A stolen token must not be enough to read the key, or
  to turn two-step sign-in on or off.
- **2026-12-22, products only in the lowest categories, and no circles.** The database refuses both, because imports and
  simultaneous changes get past checks in the code.
- **2026-12-22, a closure table for categories.** Menu, breadcrumbs and search in a whole branch need one query each.
  Triggers fill it, so no code can forget it.
- **2026-12-22, tests and builds only in containers.** Everyone gets the same versions, and nothing has to be installed.

## Lessons

- **Tests that share a database must take away what they add.** The order of the test classes differs between computers, so leftover
  products made other tests fail on one and not on another.
- **The same total is not the same order.** Two orders at the same moment can both want the last credit or the last gift, and
  neither shows in the total. So the amount due and the offers are compared as well, and React sends both amounts.
- **A row version does not cover the rows below it.** Changing the quantity of a cart item leaves the row of its cart alone,
  so its version stays the same and the next request overwrites the change. `EfUnitOfWork` therefore writes the cart
  with every change of its items, and `RepeatOnConflictAsync` reads again and repeats. Work inside it must load
  everything itself: loaded entities are dropped after a conflict.
- **Counting wrong passwords:** reading, adding one and saving loses counts when guesses arrive together. An attempt is
  taken with one atomic update before the password is checked. No transaction stays open while a password is hashed,
  because waiting requests would use up the database connections.
- **Identity saves every column of a user.** A value that changed in the database meanwhile is overwritten, unless it is
  left out of the update.
- **A token in an address ends up in logs.** WebSockets need it there, so that address must not be logged. `access_log off` in a
  location is not enough: nginx refuses some requests (too large a header, a bad request line) before it picks one, so
  the server's log format leaves out every query string. Its error log quotes the address and cannot be formatted. And
  ASP.NET logs it as soon as somebody turns `Microsoft` up to `Information`.
- **Uploaded pictures can be anything.** Check the first bytes, not only the name, and take no SVG: it can hold scripts.
- **.NET 11.0.1 crashed (exit code 139)** in the thread of tiered compilation. It is turned off in `docker-compose.yml`;
  whether that cures it is still open, see `TODO.md`.
- **A test that never failed proves little.** Several tests passed without the code they were written for. Take the fix
  out for a moment and see the test fail.
- **PgBouncer hides sessions.** `LISTEN` and session locks need the direct connection to PostgreSQL.
- **The browser check runs out of guest orders.** The API takes only a few orders per hour without an account, so a
  script that is repeated ends in 429 on "Place order". `scripts/preview.sh down` and `up` starts the count anew.
- **A fake that is kinder than the real API hides bugs.** "Remove picture" passed its test and did nothing, because the API reads
  null in a picture field as "keep it". When a page sends something new, look at how the server treats it and let the fake
  do the same.
