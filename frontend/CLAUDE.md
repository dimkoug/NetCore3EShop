# React shop

- `src/api.ts` is the only file that talks to the API; `src/shop.tsx` holds cart, sign-in and messages for all pages.
- Search, filters and page number live in the address, not in state.
- Read `DESIGN.md` before changing how something looks. Styles are Tailwind classes with the tokens of `src/styles.css`;
  other colours do not exist.
- Buttons, fields, dialogs, tables and the like come from `src/ui`, which knows nothing about the shop.
- No `<style>`, no `data:` addresses, nothing from other sites: the policy in `nginx.conf` refuses them.
- The management area is `src/manage`. A simple section is one entry in `sections.ts`; a new kind of input goes in `fields.tsx`.
  What only one section has is a component of its own in the maps `lists`, `intros` (above the form) and `extras` (below it) of
  `ManageApp.tsx`.
- Its pages call the API with `useManageApi` and `send` of `useManage`, never with `request`: they handle an ended sign-in.
- Tests of it use `tests/fakeManageApi.ts` and open the app through `routes`, because `useBlocker` needs a data router.
  `tests/fakeSales.ts` has the rules for orders, customers and offers; `tests/fakeHub.ts` replaces SignalR in all tests.
- Tests click through the whole app against `tests/fakeApi.ts`. When the API changes, change the fake with it.
- `scripts/check.sh frontend` also checks the types.
