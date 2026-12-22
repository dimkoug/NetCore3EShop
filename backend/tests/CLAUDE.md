# Tests

- `Domain.Tests` for rules, `Application.Tests` for use cases with the fakes of `InMemoryStore.cs`, `IntegrationTests`
  for everything that needs HTTP or PostgreSQL. `frontend/` tests the scripts of the MVC shop.
- `ShopFixture` starts a real database with the demo catalogue once per test process. Its helpers: `QueryAsync`,
  `Browser`, `SignedInBrowserAsync`, `ApiClient`, `SubmitAsync`.
- Test classes share that database and other tests rely on the demo data. Roll changes to it back in a transaction, or
  add rows with titles of their own.
- Products go only in the lowest categories, for example 14 (Coffee); 3 (Home) is above it.
- `run.sh` runs the suites side by side. New classes are picked up by themselves.
- `duplicate key ... IX_ShoppingCarts_UserId` in the output comes from a test that provokes it, not from a failure.
