# Architecture

An e-shop with a React front end, a REST API and a management area, on .NET 11 and PostgreSQL. This document explains how the code
is divided, how a request travels through it, and why it is built this way. How to run it is in the
[README](README.md), the words of the shop are in [CONTEXT](CONTEXT.md).

## Running system

```mermaid
flowchart LR
    customer([Customer or owner]) --> frontend[frontend<br/>React on nginx]
    frontend -->|/api and pictures| api[api<br/>ShopProject.Api]
    api --> pgbouncer[pgbouncer]
    pgbouncer --> db[(db<br/>PostgreSQL 19)]
    db -.->|new orders| api
    migrator[migrator<br/>ShopProject.DbMigrator] --> db
    api --- uploads[/uploads volume/]
```

| Container | Task |
|---|---|
| `frontend` | The React app for customers and owners: static files on nginx, which forwards `/api` and the pictures to `api`. One address for the browser, so no CORS. |
| `api` | REST API for the shop and its management, pictures, live messages about new orders. Stores uploaded files in a volume. Sends all emails. |
| `pgbouncer` | Shares a small number of database connections between all requests. |
| `db` | PostgreSQL. |
| `migrator` | Updates the schema, creates roles, the owner account and demo data, then exits. `api` waits for it. |
| `tests`, `frontend-tests` | Run the tests. Only started on request. |

**PgBouncer runs in transaction mode**: a connection belongs to a request only for the length of one transaction.
Code that uses it must therefore not rely on session state such as `LISTEN` or session-level advisory locks, and the
connection string needs `No Reset On Close=true`. Migrations do take such locks, which is why the migrator connects
straight to PostgreSQL.

## Projects

The .NET projects are in `backend/`. Dependencies point inwards only; the domain knows nothing about databases or web pages.

```mermaid
flowchart TD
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
| Api | Controllers, sign-in | Business rules, direct database queries |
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
| `Product` | Has a title, a brand, at least one category and no negative price; is not its own parent (longer circles: see [Data](#data)). |
| `ShoppingCart` | One line per product; the line disappears when its quantity reaches zero. |
| `Order` | Needs customer details and products; keeps the titles, prices and offers of the moment it was placed. |
| `Offer` | Does not end before it starts; its rule is complete and possible; a coupon offer has a code no other offer has. |
| `Voucher` | Works for one order. |
| `Customer` | Points and credit never go below zero; the customer enters a birthday only once. |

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
    Offer ||--o{ Voucher : "activated by"
    Order ||--o{ OrderOffer : used
    OrderOffer }o--o| Offer : "refers to"
    Customer |o--o{ Order : places
    Customer |o--o{ Customer : "brought in"
```

## Prices and offers

`OfferEngine.Price` (Domain) is the only place where offers are applied. It is a pure function: cart, customer, codes and
time in, a `Quote` out. `CartPricing` (Application) collects what it needs. Lists, cart and checkout use it,
so a price cannot differ between them.

An offer has a type (what it does) and, independently, conditions, an audience and a way of activation. They are stored
together as one JSON column, `Offer.Rule`, because they only mean something together and are never searched for.

How offers combine:

1. Offers on products first, the largest saving first. A piece of a product counts for one offer only, and each offer is
   applied once per order.
2. Then the one best offer on the whole cart, on what is left to pay.
3. Then the one best delivery offer.
4. Gifts, cashback and referral rewards come on top. A friend counts only with a confirmed email address, otherwise anyone
   could bring in friends that they made up.

At checkout:

- The price is worked out again. If the total, or what is left to pay after credit, is not what the customer saw, the
  order is refused with a message.
- Vouchers, offers with a limited number of uses, points and credit are guarded by PostgreSQL's row version (`xmin`).
  When two orders use the last one at the same moment, one of them is tried again, found to differ and refused.
- Cashback, points and referral credit are booked in the same transaction as the order.

Deleting an order (`OrderAdministration`) undoes all of this, also in one transaction. Rewards that were already spent
are the shop's loss: balances stop at zero.

An offer can have at most 500 special prices, because every active offer is loaded with all of its prices for each cart.

Offers for a group reach customers to whom the owner gave it, and those whose `LoyaltyLevel` has its name. The level is not stored: it
follows from the orders of the last 12 months each time a price is worked out. So a cancelled order or the passing of time needs no work.

Product lists show an offer price only where everyone gets it for a single piece, without conditions.

## How a request is handled

### Managing content

All kinds of items share one implementation:

`ManageController<TModel>` → `ICrudService<TModel>` → `IRepository<TEntity>` and `IEntityMapper<TEntity, TModel>`

- The **controller** takes and answers JSON, for owners only. Subclasses only add searches, choices and pictures.
- The **service** loads, changes and saves.
- The **mapper** translates between entity and model, and calls the entity's methods where it has rules.
- The **repository** knows which related data belongs to an entity (`Aggregate`).

Mapping is written by hand: it is short, checked by the compiler, and needs no extra library.

### Placing an order

```mermaid
sequenceDiagram
    actor Customer
    participant C as OrdersController
    participant S as CheckoutService
    participant O as Order
    participant U as IUnitOfWork
    Customer->>C: Place order
    C->>S: PlaceOrderAsync(session, customer)
    S->>S: load the cart and work out its price
    S->>O: Order.Place(customer, cart, products, quote)
    O-->>S: order with fixed prices, or DomainException
    S->>S: compare with the price the customer saw
    S->>S: use vouchers, points and credit, empty the cart
    S->>U: SaveChangesAsync()
    Note over U: everything in one transaction
    S->>S: announce the order
    S-->>C: order number
    C-->>Customer: confirmation
```

Before that, the React app leads through these steps: guest or account (skipped when signed in), address, delivery and
payment, review. The address is only kept in the open page, unless the customer saves it. A guest's order has no
`CustomerId` and earns nothing.

`POST /api/orders` has the cart's id in the request. A request with an
expired token is refused instead of becoming a guest's order.

### After the order

`Order.Status` starts at `Received`. `Order.Steps` says what the owner can do next, and `Order.Take` does it:

| Status | Owner | Customer |
|---|---|---|
| `Received` | Mark as sent, cancel | Cancel |
| `Sent` | Mark as delivered | Ask for a return |
| `Delivered` | | Ask for a return, for 14 days |
| `ReturnRequested` | Accept or refuse | |
| `Returned`, `Cancelled` | | |

Cancelling and accepting a return undo the order like deleting it does (`OrderUndo`), but only once. The customer gets an email.
A customer cannot cancel an order whose points, cashback or referral reward were already spent; otherwise the same money could be
earned again and again. The owner can. The version of the row decides when owner and customer act at the same moment.

Orders older than 14 days counted as delivered when the status was introduced, because nobody had noted it.

### Saved addresses

A customer who ticks "Save this address" at checkout gets a copy of it in `SavedAddresses`, in the transaction of the order. The
same address again moves to the front, and only the last ten are kept. Orders keep their own copy, so deleting an address changes
no order. The addresses are part of the personal data download and go with the account.

### Reviews

A customer can write one review per product, once an order with it was delivered and not taken back. Everybody sees it when the owner
has approved it. A changed review waits again. The owner's request repeats the text they saw, and is refused if the customer has
changed it since; a row version covers the same moment. The public gets the name that the customer chose, never the account.
Reviews are part of the personal data download and go with the account.

### Variants

Every colour or size is a product of its own, with its own price, stock, pictures and features, so carts, orders and offers need to know
nothing about variants. `VariantOfId` names the main product; there is only one level. Lists, search and the front page show the main
product, and a filter finds it by the features of its variants. The page of each of them offers the features in which they differ.
Without the main product its variants stand for themselves again.

### Wish list and suggestions

The wish list belongs to the account. "Save for later" in the cart puts the product on it first and then takes it out of the cart,
so a failure in between loses nothing. The number of pieces is not kept.

"Often bought together" counts the last 1000 orders with the product, without gifts and undone orders. A pair needs two orders,
because one would tell everybody what somebody bought. "Recently viewed" is only kept in the browser and is forgotten with signing out.

### Stock

`Product.Stock` is the number of pieces that can be sold, or null if the product is not counted. `Order.Place` takes the
goods, gifts included, in the transaction of the order; cancelling and accepting a return put them back. Carts reserve nothing:
a cart shows what is missing, and the order is refused until it fits. `Stock` is a concurrency token, so of two orders for the last
piece one is tried again and refused. PostgreSQL refuses a negative number as well. A gift that has run out is left out of the price.

The form of a product never changes the stock. The owner sets it with a request of its own that also says which number they saw;
if an order came in between, it is refused.

### Carts and accounts

A browser finds its cart by a random id in its `localStorage`. Every account has one
saved cart (`ShoppingCart.UserId`). `ShoppingCartService.SignInAsync` runs after every sign-in, also the one after
registering: it adds the visitor's cart to the saved one, deletes it and gives the browser the id of the saved cart. So a
signed-in customer has the same cart on every device. Quantities add up, and delivery and payment are
those of the visitor's cart. Signing out takes the id away from the browser; the cart stays with the account.
`OldCartWorker` deletes a visitor's cart 90 days after its last change.

The React app calls it through `POST /api/carts/mine`.

Two requests can change one cart at the same moment, for example a click in one tab and a sign-in in another. The cart has
a version, and `RepeatOnConflictAsync` does the later one again. If the cart has moved to the account by then, a request of
that account changes the saved cart and its answer has the new id; a visitor's request is refused, since an id alone must
not open the cart of an account. An order that is repeated must have the same amount due, offers and gifts as in
the first attempt, or it is refused.

### Telling owners about a new order

```mermaid
sequenceDiagram
    participant S as CheckoutService
    participant D as PostgreSQL
    participant B as OrderBroadcaster
    actor O as Owners in the<br/>management area
    S->>D: NOTIFY order_placed, through PgBouncer
    D-->>B: LISTEN, over a direct connection
    B-->>O: SignalR, /api/hubs/orders
```

Several copies of `api` could run, with owners connected to any of them. PostgreSQL passes the message on to all, so no
separate message server is needed. Three consequences:

- `api` needs a second connection string, `Notifications`, straight to PostgreSQL. Listening holds a connection
  open, which transaction mode does not allow.
- The order is saved first. If announcing it fails, that is logged and the customer notices nothing.
- A notification is a convenience, not a record. Orders placed while `api` or an owner is disconnected are not announced
  later; the order list has them all. The connections are restored by themselves within seconds.

The hub of the API sends `OrderPlaced` with `{"orderId", "customerName", "total"}`. A browser cannot send headers with a
WebSocket, so the hub, and nothing else, also takes the access token from the query (`access_token`). Addresses end up in
logs: nginx writes no query string into its access log, whatever the request, and has no error log for `/api/hubs/`;
the API keeps the request log of ASP.NET at `Warning`. nginx's error log still quotes the whole address of other requests
that fail, search texts included. A connection closes
when its access token expires, and the app connects again with a new one. So a sign-in that was ended can still listen
for up to an hour on a connection that was already open.

### Searching products

`CatalogController` uses `IProductCatalog`, which reads through `IProductSearch`. It loads only
what a product list shows, so lists do not pay for the related data that an edit form needs.

Every product list has pages. An index on the order of the lists, limited to visible products, keeps the first pages fast
with a million products. Pages far into a list, and the number of matches, still take time that grows with the list.

Text search uses trigram indexes (`pg_trgm`) on title and description. Brands and categories that match are looked up
first, because the indexes cannot help a condition that spans several tables. Texts of one or two letters are too short
for the indexes and read all products. The management forms look products up by title with the same indexes.

The front page (`HomePageService`, `HomePageProducts`) takes a fixed number of queries, each with a limit. For
the best offers it collects candidates, works out all their prices and takes the 12 with the largest saving in percent:

| Offers on | Candidates |
|---|---|
| Everything | The first 48 products |
| Special prices | The 48 largest savings |
| Named products | All, at most 500 for each offer |
| Brands, tags or categories | The first 48, shared equally among the brands, tags or categories that are named, but at least 12 for each |

So a small discount on many products does not push out a large one on a few. In each category or tag it looks at only 500 products,
and at fewer where an offer covers more than 10 categories or names more than 10 tags (5,000 in all, but at least 12 each). In a larger one the products it shows are
therefore not always the very first in the order.

The filters of a category (`GET /api/filters`) are the features of that category and of all below it. `GET /api/brands` has
the brands with something to sell there. A list can also be limited by price and sorted; an index on the price serves both.
Sorting and limits use the price without offers, because offers are worked out in the program and not in the database. A
product with an offer can therefore stand between cheaper-looking neighbours.

Suggestions while typing are the first results of the same search, after a pause and from three letters on.

The owner's lists of orders and customers have pages, newest first, and a search with indexes of the same kind.
`IOwnerList` serves both, and the offer form looks its customers up through it.

## Data

- **Transactions:** repositories only collect changes. `IUnitOfWork.SaveChangesAsync` writes them all or none.
- **Deleting:** brands, parent categories, locations and ordered products cannot be deleted while in use. PostgreSQL
  refuses, and `EfUnitOfWork` turns that into a message for the user.
- **Category tree:** `ParentId` says where a shop category belongs. The closure table `ShopCategoryClosure` has a row for
  every category with each one above it and the distance, so "everything below Electronics" is one lookup. The
  menus, category pages and offers use it. It also has the `Order` of the lower category, by which every list of
  categories is sorted. Triggers on `ShopCategories` keep it up to date; code only reads it.
  Owners change the tree on the page "Shop categories" by dragging or with buttons (`CategoryTree`, SortableJS);
  `CategoryArranger` refuses a move when somebody else has changed the same categories in the meantime.
- **Lowest categories:** products go only in categories without others below them. The database refuses anything else,
  and the product form offers no others.
- **No circles:** the database refuses a shop category, blog category or product that would end up below itself, also when
  two owners save at the same moment. A circle of products would otherwise crash the shop, as each shows the other.
- **Times:** moments (`CreatedAt`, `PlacedAt`) are stored in UTC. Offers start and end in the time zone of `ShopSettings`. Dates typed by a person, such as the start of an
  event, are stored as typed.
- **Queries:** entities with several collections use split queries. Menus and select lists use `ListPlainAsync`, which
  loads no related data. `QueryCountTests` fails when a page needs more queries as the shop grows (N+1).
- **Simultaneous changes:** offers, vouchers, customers and carts have a version (`xmin`). `EfUnitOfWork` turns a conflict into
  a message; for carts and orders it reads again and repeats, after a short random pause, ten times at most.
- **Schema:** migrations are in `ShopProject.Infrastructure/Persistence/Migrations` and are applied by the migrator,
  never by the running apps.

## Emails

`IEmailOutbox` stores an email in the same transaction as the change it belongs to, so there is no order without its
confirmation and no confirmation without an order. `EmailWorker` in the API sends the messages over SMTP
and deletes them afterwards; while the API is not running they wait. When sending fails it tries again for more than a
day. An email can arrive twice if the API stops at the wrong moment, but is not lost.

Emails about offers go only to customers who chose them (`Customer.WantsNews`, off at first) and have confirmed their address. Each
has a link with `NewsKey` that ends them without a sign-in, after a click on `/unsubscribe`.

- **Left carts and birthdays:** `ReminderWorker` looks once an hour, `Reminders` decides. A saved cart brings an email between one and
  seven days after its last change, at most one a week. A birthday brings one only while there is an offer for birthdays.
  One statement marks the cart or customer as emailed in the transaction that writes the email, so two copies of the API send it once.
- **Vouchers:** the owner sends them from the page of the offer. A unique index gives each customer one per offer, so
  sending again only reaches those who were not reached before.

## Security

- **Accounts** are ASP.NET Identity users, signed in with a bearer token.
- **Roles:** `Owner` manages the shop, `Client` buys. Registering always gives `Client`; the owner account is created
  by the migrator from `.env`.
- **Access:** every create, edit and delete is for owners only, as are all order pages, because orders hold personal
  details. This is set once in `ManageController`.
- **Owners need two-step sign-in:** `OwnersOnly` marks everything for owners, and refuses those who have it off. They can sign in and
  turn it on; `/manage` shows them only that. `SHOP_OWNERS_NEED_TWO_STEP=false` switches the rule off, as the tests and the preview do.
- **Uploads** get a generated name, and only picture, PDF and office files are accepted, because the web server
  publishes that folder. Through the API only pictures whose content fits their type are accepted, and a picture field
  only takes the name of a stored file. The API serves them without a sign-in (`PublicFiles`), only with the content type
  of a file that can be uploaded and with `nosniff`; SVG only for the shop's own pictures.
- **Notifications** name customers, so only owners can connect to the hub.
- **Carts in the API** are protected by their random id alone; whoever has it can see and change that cart.
  A saved cart always gets a new id, never that of the visitor's cart, which somebody else could know.
- **Behind a proxy** that handles HTTPS, `X-Forwarded-Proto` and `X-Forwarded-For` have to be sent.
- **React app:** the tokens are kept for one browser tab. The access token expires after an hour and is renewed with the
  refresh token. nginx sends a content security policy that only allows scripts from the site itself.
- **Changes to the way in:** `ShopUserManager` emails the customer after a new password, and the old address after a new one.
- **Signing out of the API** (`POST /api/auth/logout`) ends that sign-in: all its tokens carry one id, and `EndedSessions`
  keeps the ids of ended ones until their tokens have expired.
- **Other sign-ins to the API** end at once after a new password or email address, after two-step sign-in was turned on or
  off, and with the account. These change its security stamp, and tokens with an older stamp no longer count. The device
  that made the change gets new tokens in the answer. One query per request with a token checks the stamp and
  `EndedSessions` together.
- **A stolen token** is not enough to take an account over: `AccountSecurityController` asks for the password for
  everything that changes the way in, also for the key of the authenticator app. That key is never shown while two-step
  sign-in is on, and one that is not in use yet is replaced when the password changes.
- **Two-step sign-in:** wrong codes count towards the same lockout as wrong passwords. The right password alone does not
  reset that count, or whoever knows it could go on guessing codes.
- **Lockout:** `ShopUserManager` counts an attempt before it looks at the password or code, with one statement, and takes it
  back if it was right. So simultaneous guesses cannot get past the limit. Only it writes the count and the end of the
  lockout; EF leaves both out when it saves an account.
- **Passwords:** new ones need 10 characters. Five wrong ones lock the account for five minutes. `RequestLimits` also stops a connection
  that fails too often, whichever accounts it tries. Changing the email address needs the current password.
- **One account per email address** (`IdentityRules`), because a password reset has to find exactly one.
- **Limits:** `RequestLimits` allows only so many password resets, guest orders and new accounts per hour, by email address
  and by internet connection. Where anyone can enter an address, the page does not say that nothing was sent. Requests from
  internal addresses are only limited by email address, because a proxy may hide who is behind them.
- **Links in emails** use the address from the settings, never that of the request, which can be forged.
- **Crash dumps** can contain personal details. They stay in a Docker volume that is not published.
- **Secrets** are only in `.env`, which is not in the repository. All ports are bound to `127.0.0.1`.

## Errors

| Situation | Result |
|---|---|
| A business rule is broken (`DomainException`) | 400 with "problem details"; the page shows the text beside what was typed |
| Unknown address | The app shows its "not found" page; the API answers 404. A missing picture gets no HTML |
| Unexpected failure | 500 with "problem details" that say nothing about the cause; the page offers to try again |

## React app

`frontend/` is a single-page app in TypeScript with React, React Router and Tailwind CSS. Vite only bundles it while the
image is built.

- `src/api.ts` is the only file that talks to the API. `useApi` loads what a page shows.
- `src/shop.tsx` holds what all pages share: cart, sign-in and the last message.
- `src/pages` has one component per page, `src/components` what they share.
- `src/ui` has the building blocks without any knowledge of the shop, such as buttons, fields and tables, for the shop and
  the management area. `DESIGN.md` says when to use which.
- Search, filters and page number are in the address, so results can be shared and the back button works. The list is at
  `/products`; until there was a front page it was at `/`, so old addresses with a search are sent on.

### Content for visitors

Blog, events, press releases, offers and banners come from `ContentController` through `IContentPages`. `PublicContent` reads only
what is published and not deleted, so no page can forget that.

- **Lists** have 12 items and only the beginning of each text. The newest come first, by id, which the primary key serves.
- **Events** that are not over come first, compared with the time of the shop. Their times are shown as typed.
- **A blog category** includes those below it. Below a hidden category everything is hidden.
- **Offers** are those that everyone can use now without a code or voucher. The answer has only title, description and end, so
  that nothing about codes, groups or limits gets out.
- **Texts** are plain text, whatever the owner types. A banner only links to a page of the shop or to `http(s)`.

### Account pages

`/account/security` has the password, email address, two-step sign-in, the download of personal data and the end of the account, on
top of `AccountSecurityController`.

- **New tokens:** a change that ends all sign-ins answers with tokens for this one. `renewSession` stores them, so the page stays.
- **Recovery codes** are shown once and stay until the customer says that they are saved.
- **The QR code** is drawn in the browser (`qrcode.react`), so the key goes to nobody else.
- **Confirming the address of a new account** is not needed to sign in or order. The welcome email has the link, and
  `/account/security` sends it again. It ends no sign-in, as nothing about the way in changes.
- **The link to a new email address** opens `/confirm-email`, which changes it only after a click, because some mail programs open
  links by themselves.
- **Owners without two-step sign-in** see on `/manage` only the way to turn it on, or a hint where the shop does not require it.

### Management area in React

`/manage` is for owners and is loaded on its own, so customers do not download it. `src/manage/sections.ts` describes each
section: its columns, fields and place in the menu. `ListPage` and `FormPage` make lists and forms from that, and
`fields.tsx` has one input for each kind of field.

- **Who gets in:** the app asks `/api/account` for the roles when somebody signs in, and only uses them to decide what it
  offers. The API checks the role with every request.
- **Ended sign-in:** a request answered with 401 opens a dialog above the page. What was typed stays, and lists load again
  after the sign-in. So pages use `send` and `useManageApi` of `manageApi.ts`, not `request`.
- **Saving** sends the item back with what the form does not show, such as `order`; otherwise saving would reset it.
- **Leaving a changed form** asks first, also for the back button. That needs a router that knows its routes (`routes.tsx`).
- **Pictures** are uploaded as soon as they are chosen; the form then saves their names. A picture whose form is never saved
  stays in the volume.
- **Category tree** (`CategoryTree`, SortableJS): SortableJS moves elements that belong to React. So after a drop the element is put
  back first, and then React moves it by changing the tree. A refused move restores the tree from before.
- **Pictures and features of a product** (`ProductExtras`) are saved at once and load the product on their own, so that the form
  above keeps what was typed.

- **Offers:** `showWhen` of a field says for which type, audience or activation it is there. Hidden fields are not sent. The
  ready-made offers come from the API (`OfferTemplates`), because it knows the time of the shop. They are links that fill in the form.
- **Times** are shown as the API wrote them, never moved to the time zone of the browser: offers are meant in that of the
  shop, orders and vouchers in UTC.
- **Customers** can only be read and changed (`canAdd: false`). Points and credit are entered as a change, not as a new balance.
- **Live orders** (`LiveOrders`) keep one connection for the whole area and connect again after every end, at the latest after
  30 seconds, with a renewed token if needed. A refused sign-in opens the same dialog as any other request. The numbers
  of announced orders are remembered, so none is announced twice.

## Tests

| Suite | Checks | Needs |
|---|---|---|
| `ShopProject.Domain.Tests` | Business rules | Nothing |
| `ShopProject.Application.Tests` | Use cases, on an in-memory store | Nothing |
| `ShopProject.IntegrationTests` | The API over HTTP, permissions, seeding, failures, query counts | Real PostgreSQL and PgBouncer, started by the tests |
| `frontend/tests` | The whole React app, clicked through against a fake API | Node |

The first three run in the `tests` container, the last in `frontend-tests`. The `tests` container can control Docker, because it starts the databases itself; treat it
as a development tool and do not deploy it. New behaviour starts with a failing test.

## Adding things

**A simple kind of content:** entity (Domain), `DbSet` and mapping (Infrastructure), model, mapper and one `AddCrud`
line (Application), a one-line controller in `ManageSections.cs` (API), an entry in `sections.ts` (React), then a migration.

**A business rule:** a test in `Domain.Tests`, then the check in the entity's method. Controllers need no change; they
already show the message.

**Another storage for uploads:** implement `IFileStorage` and register it instead of `AddLocalFileStorage`.

## Known limits

- A product that is unpublished while it is in a cart is still shown there; the customer only learns at checkout that
  it has to be removed.
- The payment method is recorded, but nothing is charged.
- An order that was placed before a product was counted still puts its goods back when it is cancelled.
- The owner gets no warning when stock runs low; the list of products shows it.
- Lists of products show no stars, and nothing tells the owner that a review waits except the list of reviews.
- Search by text and price only looks at the main product, not at its variants. Reviews belong to one variant.
- Only a whole order can be returned, and money is paid back outside the shop.
- The owner is not told about a request to return an order; it shows in the list of orders.
- An order placed as a guest is not in the account that is made later with the same email address.
- Only customers with an account get an email about a cart they left; the shop does not know the address of a visitor.
- Banners are only shown on the front page, those of the place "Top".
- `RequestLimits` counts in memory: it starts again after a restart, and several copies of `api` would each count for themselves.
