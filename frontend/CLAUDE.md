# React shop

- `src/api.ts` is the only file that talks to the API; `src/shop.tsx` holds cart, sign-in and messages for all pages.
- Search, filters and page number live in the address, not in state.
- Read `DESIGN.md` before changing how something looks. Styles are Tailwind classes with the tokens of `src/styles.css`;
  other colours do not exist.
- Buttons, fields, dialogs, tables and the like come from `src/ui`, which knows nothing about the shop.
- No `<style>`, no `data:` addresses, nothing from other sites: the policy in `nginx.conf` refuses them.
- Tests click through the whole app against `tests/fakeApi.ts`. When the API changes, change the fake with it.
- `scripts/check.sh frontend` also checks the types.
