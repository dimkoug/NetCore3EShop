# Backend

Dependencies point inwards: `MVC`, `Api`, `DbMigrator` → `Infrastructure` → `Application` → `Domain`.

| What | Where |
|---|---|
| Business rules | Methods of the entities in `Domain`; a broken rule throws `DomainException` with a text for the user |
| Use cases, models, mappers | `Application`; what it needs from outside is an interface in `Abstractions/` |
| Queries, mapping, migrations | `Infrastructure/Persistence`; controllers never query the database |
| Conflicts that PostgreSQL finds | `EfUnitOfWork` turns them into a `DomainException`; `RepeatOnConflictAsync` reads again and repeats, for carts and orders |

- Most content needs no service of its own: `CrudService`, `CrudController`, `ManageController` (API), one `AddCrud` line.
- Category tree: write `ParentId`, read `ShopCategoryClosure`. Triggers keep it up to date and also refuse circles and
  products outside the lowest categories (migration `CategoryClosure`).
- PgBouncer runs in transaction mode: nothing may depend on a database session outside a transaction.
- The shop's content policy forbids inline scripts, styles and event handlers in views. Scripts go in `wwwroot/js`.
- Lists can have a million rows: page them, and check that an index serves the query.
- Changed entities need a migration: use the skill `add-migration`.
