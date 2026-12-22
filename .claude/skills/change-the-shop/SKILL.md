---
name: change-the-shop
description: The way from a request to a finished change in this project. Use when adding or changing a feature, a rule, an API endpoint or a page, and when fixing a bug.
---

1. **Know the words.** Look up unknown ones in `CONTEXT.md`. Before you change how something works, read its section in
   `architecture.md` and search `MEMORY.md`: the reason may be written there.
2. **Choose the place.** A rule belongs in `Domain`, a use case in `Application`, a query in `Infrastructure`, an
   address in `Api`, a page in `frontend/src`. What must hold whatever code writes the data belongs in the database.
3. **Write the test and see it fail**, for the reason you expect and not for a typo or a missing address.

   | Change | Test in |
   |---|---|
   | Rule | `Domain.Tests` |
   | Use case | `Application.Tests` |
   | API, database, sign-in | `IntegrationTests` |
   | Page | `frontend/tests` |

4. **Write the least code that passes.** While you work: `scripts/check.sh <TestClass>` or `scripts/check.sh frontend`.
5. **Ask what can go wrong:** no token, the wrong role, somebody else's data, two requests at once, a million rows, HTML
   in a text, a double click, a session that ended. Add a test for each that applies.
6. **More skills:** changed entities need `add-migration`; changed pages, scripts or sign-in need `check-in-browser`.
7. **Run `scripts/check.sh`** and read your own diff.
8. **Correct the documents** your change made wrong, and tick off `TODO.md`. A surprising choice or a hard-won lesson
   goes in `MEMORY.md`.
9. **Commit, push and rebuild the user's shop only when asked.** Say what was tested and what was not.
