---
name: add-migration
description: Add or change an EF Core database migration in this project. Use after changing entities, their mapping, indexes, constraints or triggers.
---

1. Change the entity and `ApplicationDbContext` first. The whole solution has to compile, tests included.
2. Create the migration in the container:

   ```
   docker compose run --rm --build tests dotnet ef migrations add <Name> -p ShopProject.Infrastructure -s ShopProject.DbMigrator -o Persistence/Migrations
   ```

3. Read what was generated. Names are PascalCase, class names start with the time; both are normal here.
4. Existing shops have data: fill new columns and tables in `Up`, and stop with a clear message if the data does not
   allow the change. Undo triggers and functions in `Down`; EF does not know them.
5. Never change a migration that is on `master`; add another one. One that was never committed can still be edited,
   together with its `Designer` file and the snapshot.
6. Test the upgrade with existing rows: see `Upgrading_a_shop_fills_the_table_from_its_categories` in
   `CategoryClosureTests`.
7. Run `scripts/check.sh`. The user's own shop gets the migration with `docker compose up -d --build`; ask first.
