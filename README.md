# .NET E-Shop

An e-shop with a content management area: a React and Tailwind CSS shop on a REST API, and an ASP.NET Core MVC shop with
the management area. Built on .NET 11, PostgreSQL 19 and PgBouncer.

## Run it

You need Docker.

```
cp .env.example .env      # then set the passwords in it
docker compose up -d --build
```

| What | Where |
|---|---|
| React shop | http://localhost:5082 |
| MVC shop and management area | http://localhost:5080 |
| API | http://localhost:5081/api/products |
| PostgreSQL through PgBouncer | localhost:6432 |

Sign in to the MVC shop with the owner account from `.env` to manage the shop. While the management area is open, a
message appears the moment a customer places an order in either shop. Visitors who register become clients; owner accounts
are only created by the migrator.

With `SEED_DEMO_DATA=true` the database starts with a demo catalogue, content, offers and orders. Demo data is only added
while the catalogue is empty. `docker compose down -v` deletes the database and uploads, for a fresh start.

## What is in it

Products with categories, features, tags and offers; shopping cart and checkout; blog, events, press releases,
appointments and banners; separate views for owners and visitors; a REST API; live notifications of new orders.

## Structure

`backend/` holds the .NET solution and its tests, `frontend/` the React shop and its tests. `docker-compose.yml` and
`.env` are in the root.

[architecture.md](architecture.md) explains the projects, how they depend on each other, and why.

A new simple kind of content needs an entity, a model, a mapper, one `AddCrud` line in
`ShopProject.Application/DependencyInjection.cs`, a one-line controller and its views.

## Develop

Everything runs in containers; you need Docker and an editor, no .NET SDK or Node.

Rebuild and restart what you changed after every save:

```
docker compose watch web frontend
```

Run all tests: the .NET solution, then the React shop. The integration tests start their own PostgreSQL and
PgBouncer, for which the test container gets access to Docker:

```
docker compose run --rm --build tests
docker compose run --rm --build frontend-tests
```

Add a migration after changing the entities. It is applied the next time the shop starts:

```
docker compose run --rm --build tests dotnet ef migrations add <Name> -p ShopProject.Infrastructure -s ShopProject.DbMigrator -o Persistence/Migrations
docker compose up -d --build
```

## API

Browsing, carts and registering are open; orders need a signed-in customer, changing tags an owner.

| Request | Purpose |
|---|---|
| `GET /api/products?q=&attribute=&categoryId=&page=&pageSize=` | Search. `attribute` can be repeated. |
| `GET /api/products/{id}` | One product |
| `GET /api/categories`, `GET /api/filters?categoryId=` | Category tree, feature values to filter by |
| `POST /api/carts`, `GET /api/carts/{id}` | New cart, its contents |
| `POST /api/carts/{id}/items` `{"productId": 1}`, `DELETE /api/carts/{id}/items/{productId}` | One more, one less |
| `POST /api/auth/register`, `POST /api/auth/login` `{"email": "...", "password": "..."}` | Account, access token |
| `POST /api/orders` | Order a cart |
| `/api/tags` | Read, and for owners create, change and delete |

Send the token as `Authorization: Bearer <accessToken>`. Refused requests answer with "problem details"; the text in
`detail` or `errors` can be shown to the user.

## Front ends

**React shop** (`frontend/`): React, TypeScript and Tailwind CSS. Vite bundles it while the image is built; nginx serves the
files and forwards `/api` and pictures. Colours and shared styles are in `src/styles.css`.

**MVC shop** (`backend/ShopProject.MVC`): Bootstrap 5.3, Bootstrap Icons and the Commissioner typeface are served from `backend/ShopProject.MVC/wwwroot/lib`; there is no
build step. The theme is `wwwroot/css/site.css`. jQuery is only loaded on pages that validate forms, and stays on 3.7
because `jquery-validation-unobtrusive` does not work with jQuery 4 yet. Admin sections are listed in
`Utilities/CmsMenu.cs`.

`QueryCountTests` fails if a page starts to need more database queries as the shop grows (N+1).

## Upgrading from the .NET 5 version

- The database is now PostgreSQL with a new schema. Data from the old SQL Server database is not carried over.
- Set `SEED_OWNER_EMAIL` and `SEED_OWNER_PASSWORD`: visitors can no longer register as an owner.
- API clients must sign in as an owner to change tags.
- Open `backend/ShopProject.slnx`; it replaces `ShopProject.sln`.

## Todo

- Public pages for blog, events, press releases and offers (they are still empty)
- Apply offer prices in the cart; hide unpublished and deleted items from the MVC shop (the React shop does)
- A real email sender (messages are currently discarded)
- API for blog, events and the other content
