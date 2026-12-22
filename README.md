# .NET E-Shop

An e-shop with a content management area, built with ASP.NET Core MVC on .NET 11, PostgreSQL 19 and PgBouncer.

## Run it

You need Docker.

```
cp .env.example .env      # then set the passwords in it
docker compose up -d --build
```

| What | Where |
|---|---|
| Shop | http://localhost:5080 |
| API | http://localhost:5081/api/tags |
| PostgreSQL through PgBouncer | localhost:6432 |

Sign in with the owner account from `.env` to manage the shop. Visitors who register become clients; owner accounts
are only created by the migrator.

With `SEED_DEMO_DATA=true` the database starts with a demo catalogue, content, offers and orders. Demo data is only added
while the catalogue is empty. `docker compose down -v` deletes the database and uploads, for a fresh start.

## What is in it

Products with categories, features, tags and offers; shopping cart and checkout; blog, events, press releases,
appointments and banners; separate views for owners and visitors; a REST API for tags (others to follow).

## Structure

| Project | Responsibility |
|---|---|
| `ShopProject.Domain` | Business rules, no dependencies. `Product`, `ShoppingCart`, `Order` and `Offer` protect their own rules; blog, events and similar are plain data. |
| `ShopProject.Application` | Use cases, models, and the interfaces they need (repositories, file storage). |
| `ShopProject.Infrastructure` | EF Core with PostgreSQL, uploads, demo data. |
| `ShopProject.DbMigrator` | Applies migrations, seeds, exits. |
| `ShopProject.MVC`, `ShopProject.Api` | The web front ends. |

The apps connect through PgBouncer in transaction mode, so their connection string needs `No Reset On Close=true`, and
code must not rely on session state such as advisory locks or `LISTEN`. The migrator connects straight to PostgreSQL.

A new simple kind of content needs an entity, a model, a mapper, one `AddCrud` line in
`ShopProject.Application/DependencyInjection.cs`, a one-line controller and its views.

## Develop

Install the .NET 11 SDK and stop the containerised shop with `docker compose stop web`. Then, in PowerShell:

```
$env:ConnectionStrings__DefaultContext = "Host=localhost;Port=6432;Database=eshop;Username=eshop;Password=<from .env>;No Reset On Close=true"
dotnet run --project ShopProject.MVC
```

Tests (the integration tests start their own PostgreSQL and PgBouncer, so Docker must be running):

```
dotnet test --solution ShopProject.slnx
node --test tests/frontend/password-strength.test.mjs
```

New migration:

```
dotnet tool restore
dotnet ef migrations add <Name> -p ShopProject.Infrastructure -s ShopProject.DbMigrator -o Persistence/Migrations
docker compose up -d --build
```

## API

Reading is open. Changes need a token of an owner account:

```
POST /api/auth/login   {"email": "...", "password": "..."}   ->   {"accessToken": "...", ...}
POST /api/tags         Authorization: Bearer <accessToken>
```

## Front end

Bootstrap 5.3, Bootstrap Icons and the Commissioner typeface are served from `ShopProject.MVC/wwwroot/lib`; there is no
build step. The theme is `wwwroot/css/site.css`. jQuery is only loaded on pages that validate forms, and stays on 3.7
because `jquery-validation-unobtrusive` does not work with jQuery 4 yet. Admin sections are listed in
`Utilities/CmsMenu.cs`.

`QueryCountTests` fails if a page starts to need more database queries as the shop grows (N+1).

## Upgrading from the .NET 5 version

- The database is now PostgreSQL with a new schema. Data from the old SQL Server database is not carried over.
- Set `SEED_OWNER_EMAIL` and `SEED_OWNER_PASSWORD`: visitors can no longer register as an owner.
- API clients must sign in as an owner to change tags.
- Open `ShopProject.slnx`; it replaces `ShopProject.sln`.

## Todo

- Public pages for blog, events, press releases and offers (they are still empty)
- Apply offer prices in the cart; hide unpublished and deleted items from the shop
- A real email sender (messages are currently discarded)
- API for the remaining content
