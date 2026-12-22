# React shop

- `src/api.ts` is the only file that talks to the API; `src/shop.tsx` holds cart, sign-in and messages for all pages.
- Search, filters and page number live in the address, not in state.
- Styles are Tailwind classes; colours and shared ones such as `button` are in `src/styles.css`.
- Tests click through the whole app against `tests/fakeApi.ts`. When the API changes, change the fake with it.
- `scripts/check.sh frontend` also checks the types.
