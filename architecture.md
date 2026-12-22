# Architecture

An e-shop with a management area and a small REST API, on .NET 11 and PostgreSQL. This document explains how the code
is divided, how a request travels through it, and why it is built this way. How to run it is in the
[README](README.md).

## Running system

```mermaid
flowchart LR
    visitor([Visitor or owner]) --> web[web<br/>ShopProject.MVC]
    client([API client]) --> api[api<br/>ShopProject.Api]
    web --> pgbouncer[pgbouncer]
    api --> pgbouncer
    pgbouncer --> db[(db<br/>PostgreSQL 19)]
    migrator[migrator<br/>ShopProject.DbMigrator] --> db
    web --- uploads[/uploads volume/]
```

| Container | Task |
|---|---|
| `web` | The shop and the management area, rendered on the server. Stores uploaded files in a volume. |
| `api` | REST API. Covers tags so far. |
| `pgbouncer` | Shares a small number of database connections between all requests. |
| `db` | PostgreSQL. |
| `migrator` | Updates the schema, creates roles, the owner account and demo data, then exits. `web` and `api` wait for it. |
| `tests` | Runs all tests. Only started on request. |

**PgBouncer runs in transaction mode**: a connection belongs to a request only for the length of one transaction.
Code that uses it must therefore not rely on session state such as `LISTEN` or session-level advisory locks, and the
connection string needs `No Reset On Close=true`. Migrations do take such locks, which is why the migrator connects
straight to PostgreSQL.

## Projects

Everything is in `backend/`. Dependencies point inwards only; the domain knows nothing about databases or web pages.

```mermaid
flowchart TD
    MVC[ShopProject.MVC] --> Infrastructure
    Api[ShopProject.Api] --> Infrastructure
    DbMigrator[ShopProject.DbMigrator] --> Infrastructure
    Infrastructure[ShopProject.Infrastructure] --> Application[ShopProject.Application]
    Application --> Domain[ShopProject.Domain]
```

| Project | Contains | Must not contain |
|---|---|---|
| Domain | Entities and business rules | References to any other project or package |
| Application | Use cases, the models the outside world sees, and the interfaces it needs (`Abstractions/`) | EF Core, HTTP |
| Infrastructure | EF Core mapping, repositories, migrations, file storage, seeding | Business rules |
| MVC, Api | Controllers, views, sign-in | Business rules, direct database queries |
| DbMigrator | Start-up code for `DatabaseInitializer` | |

The application layer defines interfaces such as `IRepository<T>` and `IFileStorage`; the infrastructure layer
implements them. That is what lets the application tests run on an in-memory store without a database.
`AddApplication()` and `AddInfrastructure()` register each layer.

## Domain

There are two kinds of entities, and the difference is deliberate.

**Entities with rules** have private setters and change only through methods that check the rules. A broken rule throws
a `DomainException`, whose message is written for the user.

| Entity | Rules it protects |
|---|---|
| `Product` | Has a title, a brand, at least one category and no negative price; is not its own parent. |
| `ShoppingCart` | One line per product; the line disappears when its quantity reaches zero. |
| `Order` | Needs customer details and products; keeps the prices of the moment it was placed; its total follows from its lines. |
| `Offer` | Does not end before it starts; one price per product. |

**Simple content** (`ContentEntity`: blog posts, events, banners, tags, brands and so on) has no rules beyond "can be
published", so these are plain classes with public setters. Giving them the same treatment would add code and protect
nothing.

```mermaid
erDiagram
    Brand ||--o{ Product : makes
    Product }o--o{ ShopCategory : "is in"
    Product }o--o{ FeatureAttribute : has
    Product |o--o{ Product : "goes well with"
    Feature ||--o{ FeatureAttribute : "has values"
    Feature }o--o{ ShopCategory : filters
    ShopCategory |o--o{ ShopCategory : contains
    ShoppingCart ||--o{ CartItem : contains
    CartItem }o--|| Product : "refers to"
    Order ||--o{ OrderLine : contains
    OrderLine }o--|| Product : "refers to"
    Offer ||--o{ OfferLine : contains
    OfferLine }o--|| Product : "refers to"
```

## How a request is handled

### Managing content

All 16 kinds of items share one implementation:

`CrudController<TModel>` → `ICrudService<TModel>` → `IRepository<TEntity>` and `IEntityMapper<TEntity, TModel>`

- The **controller** handles forms, uploads and redirects. Subclasses only add select lists and files.
- The **service** loads, changes and saves.
- The **mapper** translates between entity and model, and calls the entity's methods where it has rules.
- The **repository** knows which related data belongs to an entity (`Aggregate`).

Mapping is written by hand: it is short, checked by the compiler, and needs no extra library.

### Placing an order

```mermaid
sequenceDiagram
    actor Customer
    participant C as CheckoutController
    participant S as CheckoutService
    participant O as Order
    participant U as IUnitOfWork
    Customer->>C: Place order
    C->>S: PlaceOrderAsync(session, customer)
    S->>S: load the cart and its products
    S->>O: Order.Place(customer, cart, products)
    O-->>S: order with fixed prices, or DomainException
    S->>S: empty the cart
    S->>U: SaveChangesAsync()
    Note over U: order and empty cart in one transaction
    S-->>C: order number
    C-->>Customer: confirmation
```

### Searching products

`HomeController`, category and brand pages use `IProductCatalog`, which reads through `IProductSearch`. It loads only
what a product list shows, so lists do not pay for the related data that an edit form needs.

## Data

- **Transactions:** repositories only collect changes. `IUnitOfWork.SaveChangesAsync` writes them all or none.
- **Deleting:** brands, parent categories, locations and ordered products cannot be deleted while in use. PostgreSQL
  refuses, and `EfUnitOfWork` turns that into a message for the user.
- **Times:** moments (`CreatedAt`, `PlacedAt`) are stored in UTC. Dates typed by a person, such as the start of an
  event, are stored as typed.
- **Queries:** entities with several collections use split queries. Menus and select lists use `ListPlainAsync`, which
  loads no related data. `QueryCountTests` fails when a page needs more queries as the shop grows (N+1).
- **Schema:** migrations are in `ShopProject.Infrastructure/Persistence/Migrations` and are applied by the migrator,
  never by the running apps.

## Security

- **Accounts** are ASP.NET Identity users, shared by both apps: a cookie in the shop, a bearer token in the API.
- **Roles:** `Owner` manages the shop, `Client` buys. Registering always gives `Client`; the owner account is created
  by the migrator from `.env`.
- **Access:** every create, edit and delete is for owners only, as are all order pages, because orders hold personal
  details. This is set once in `CrudController`.
- **Uploads** get a generated name, and only picture, PDF and office files are accepted, because the web server
  publishes that folder.
- **Forms** carry an antiforgery token. Known exception: adding to and removing from the cart are plain links.
- **Secrets** are only in `.env`, which is not in the repository. All ports are bound to `127.0.0.1`.

## Errors

| Situation | Result |
|---|---|
| A business rule is broken (`DomainException`) | The form or list is shown again with the message |
| Page not found, or another 4xx | `Views/Error/Status.cshtml`, for page requests only; a missing picture gets no HTML |
| Unexpected failure | `Views/Error/Error.cshtml`, which does not use the shop layout, because that needs the database |

## Front end

Razor views with Bootstrap 5.3, served from `ShopProject.MVC/wwwroot/lib` without a build step or CDN.

- `wwwroot/css/site.css` is the theme of both the shop and the management area.
- `_Layout.cshtml` is the shop, `_CmsLayout.cshtml` the management area, whose menu is defined in `CmsMenu.cs`.
- `_ProductShelves.cshtml` shows products everywhere they are listed.
- JavaScript is limited to form validation, the password meter and the dependent select boxes for product features.

## Tests

| Suite | Checks | Needs |
|---|---|---|
| `ShopProject.Domain.Tests` | Business rules | Nothing |
| `ShopProject.Application.Tests` | Use cases, on an in-memory store | Nothing |
| `ShopProject.IntegrationTests` | Both apps over HTTP, permissions, seeding, error pages, query counts | Real PostgreSQL and PgBouncer, started by the tests |
| `frontend` | The password meter | Node |

They run in the `tests` container. That container can control Docker, because it starts the databases itself; treat it
as a development tool and do not deploy it. New behaviour starts with a failing test.

## Adding things

**A simple kind of content:** entity (Domain), `DbSet` and mapping (Infrastructure), model, mapper and one `AddCrud`
line (Application), a one-line controller, views and an entry in `CmsMenu` (MVC), then a migration.

**A business rule:** a test in `Domain.Tests`, then the check in the entity's method. Controllers need no change; they
already show the message.

**Another storage for uploads:** implement `IFileStorage` and register it instead of `AddLocalFileStorage`.

## Known limits

- The shop shows products that are unpublished or marked as deleted.
- Offer prices are not applied in the cart.
- The public pages for blog, events, press releases and offers are empty.
- Emails are discarded (`NullEmailSender`).
- Sessions, which hold the cart's id, are kept in the memory of `web`. Restarting it empties visitors' carts, and
  running several copies would need a shared session store.
