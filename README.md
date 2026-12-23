# .NET E-Shop

An e-shop with a management area for its owner: a React and Tailwind CSS app on a REST API. Built on .NET 11,
PostgreSQL 19 and PgBouncer.

## Run it

You need Docker.

```
cp .env.example .env      # then set the passwords in it
docker compose up -d --build
```

| What | Where |
|---|---|
| Shop | http://localhost:5082 |
| Management area, for owners | http://localhost:5082/manage |
| API | http://localhost:5081/api/products |
| Emails that the shop sends | http://localhost:5083 |
| PostgreSQL through PgBouncer | localhost:6432 |

Sign in with the owner account from `.env` to manage the shop. While the management area is open, a
message appears the moment a customer places an order. Visitors who register become clients; owner accounts
are only created by the migrator.

With `SEED_DEMO_DATA=true` the database starts with a demo catalogue, content, offers and orders. Demo data is only added
while the catalogue is empty. `docker compose down -v` deletes the database and uploads, for a fresh start.

## What is in it

Products with categories, features and tags; offers, coupon codes, vouchers, points and store credit; shopping cart and checkout; blog, events, press releases,
appointments and banners; separate views for owners and visitors; a REST API; live notifications of new orders.

## Offers

Owners add offers under Offers. "Choose one of the ready-made offers" lists every kind as a form that is already filled in:

- **Products:** percentage, amount or fixed price, by product, category, brand or tag; clearance and flash sales
- **Quantity:** buy X get Y, quantity steps, cheapest one free or cheaper
- **Combinations:** bundles, cross-selling, gifts, mix and match
- **Whole cart:** percentage or amount, minimum spend or number of products, steps, cashback
- **Customers:** first order, groups such as Gold or B2B, selected customers, birthday, referral, abandoned cart, returning
- **Delivery:** cheaper or free, from an amount, standard or next day

Each kind can start automatically or need a coupon code, a single-use voucher, points, certain customers or a payment
method. [How offers combine](architecture.md#prices-and-offers) is explained in the architecture.

Customers earn 1 point per euro spent on products. They see points, credit and their referral code under
"Points and benefits" or "Account". Owners set groups and balances under Customers.

The management area opens only for owners with two-step sign-in. On the first visit it shows where to turn it on; you need an
authenticator app on your phone. Keep the recovery codes: without phone and codes nobody gets in.

Delivery prices and the time zone in which offers start and end are in `.env`.

## Email

Customers get an email when they order, forget their password, or change their password or address. Until you set a mail server,
nothing leaves your machine: all messages appear at http://localhost:5083. The API sends the emails; while
it is not running they wait. To send real emails, set `SMTP_HOST` and the
settings next to it in `.env`; every provider that offers SMTP works. Set `FRONTEND_ADDRESS` too, or
the links lead to `localhost`.

## After a crash

If .NET itself crashes (exit code 139), `api` leaves a dump and a readable `.crashreport.json`:

```
docker compose cp api:/dumps ./dumps
```

Dumps can contain customers' details and passwords, so do not share or commit them.

## Structure

`backend/` holds the .NET solution and its tests, `frontend/` the React app and its tests. `docker-compose.yml` and
`.env` are in the root.

[architecture.md](architecture.md) explains the projects, how they depend on each other, and why.

How to add a simple kind of content is under "Adding things" there.

## Develop

Everything runs in containers; you need Docker and an editor, no .NET SDK or Node.

Rebuild and restart what you changed after every save:

```
docker compose watch api frontend
```

Run all tests, the .NET solution and the React app side by side (`scripts/check.sh`), or one after the other. The integration tests start their own PostgreSQL and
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

Browsing, carts, registering and ordering are open to everyone; changing tags and everything under `/api/manage` needs
an owner.

| Request | Purpose |
|---|---|
| `GET /api/home` | The front page: departments with up to four categories, at most 12 products on offer and 12 featured ones |
| `GET /api/products?q=&attribute=&brand=&minPrice=&maxPrice=&categoryId=&sort=&page=&pageSize=` | Search. `attribute` and `brand` (an id) can be repeated. A category includes those below it. `sort` is `recommended`, `priceUp`, `priceDown` or `newest`. Prices are meant without offers |
| `GET /api/products/{id}` | One product |
| `GET /api/categories`, `GET /api/filters?categoryId=`, `GET /api/brands?categoryId=` | Category tree; feature values and brands to filter by |
| `GET /api/blog?categoryId=&page=`, `/api/events?page=`, `/api/press-releases?page=`, each with `/{id}` | Published content, 12 per page with the beginning of each text; one item with all of it. Events that are not over come first |
| `GET /api/blog/categories`, `GET /api/offers`, `GET /api/banners?location=TOP` | Blog categories; running offers that everyone can use without a code; banners of one place (`TOP`, `BOTTOM`, `LEFT`, `RIGHT`) |
| `POST /api/carts`, `GET /api/carts/{id}` | New cart, its contents |
| `POST /api/carts/{id}/items` `{"productId": 1, "quantity": 2}`, `DELETE /api/carts/{id}/items/{productId}?quantity=` | Some more (at most 10 at once), some less; one if `quantity` is missing. After signing in, the answer to any change can have another `id`: use that one from then on |
| `PUT /api/carts/{id}/choices` `{"delivery": "Express", "payment": "BankTransfer", "useCredit": false}` | Delivery (`Standard`, `Express`) and payment (`BankTransfer`, `CashOnDelivery`) |
| `POST /api/carts/{id}/codes` `{"code": "WELCOME10"}`, `DELETE /api/carts/{id}/codes/{code}` | Coupon code or voucher |
| `POST /api/carts/mine` `{"cartId": "..."}` | After signing in: add this cart to the one saved with the account and answer with that. Use its id from then on |
| `PUT` or `DELETE /api/carts/{id}/points/{offerId}` | Pay for an offer with points, or not |
| `GET /api/account`, `PUT /api/account/birthday` | Email, roles, points, credit, referral code; enter the birthday once |
| `PUT /api/account/news` `{"wanted": true}`, `POST /api/account/news/stop` `{"key"}` | Emails about offers; stop them with the key from the link in one of them, without a token |
| `GET /api/manage/offers/{id}/prices`, `PUT`, `DELETE .../prices/{productId}` `{"price": 9.90}` | For owners: the special prices of an offer |
| `POST /api/manage/offers/{id}/vouchers/email` `{"group": null}` | For owners: email a voucher to every customer, or a group, who wants such emails and has none for this offer. Answers `sent` |
| `GET /api/account/orders?page=`, `GET .../{id}` | The orders of the account, 10 per page; one with its products, address and what the customer can do |
| `POST /api/account/orders/{id}/cancel`, `POST .../{id}/return` `{"reason"}` | Cancel an order that was not sent; ask to return one until 14 days after delivery |
| `GET /api/account/addresses`, `DELETE .../{id}` | The addresses kept with `"saveAddress": true` in an order, the last one first; delete one |
| `GET /api/products/by-id?ids=1&ids=2` | Up to 24 products in this order, without hidden ones |
| `GET /api/products/{id}` → `variants` | The product in other colours or sizes, itself included. In lists `hasVariants` says that there is a choice |
| `GET /api/account/wishes`, `PUT`, `DELETE .../{productId}` | The wish list, the last one first and at most 100; add or remove a product |
| `GET /api/products/{id}/reviews?page=` | Approved reviews, 10 per page, the last one first. The average is in `GET /api/products/{id}` |
| `GET`, `PUT`, `DELETE /api/account/reviews/{productId}` `{"stars", "name", "text"}` | The customer's own review and whether they can write one; write or change it; delete it |
| `GET /api/manage/reviews?q=&page=`, `GET`, `PUT .../{id}` | Reviews for the owner, waiting ones first. `PUT` sends the review back as it was read, with a new `status` |
| `GET /api/account/security` | Whether two-step sign-in is on, how many recovery codes are left, `emailConfirmed`, and `twoFactorRequired` for owners who cannot manage the shop without it |
| `POST /api/account/security/email/confirmation` | Email the link that confirms the present address again |
| `PUT /api/account/security/password` `{"currentPassword", "newPassword"}` | New password. Answers with new tokens, as all others stop working |
| `POST /api/account/security/email` `{"newEmail", "password"}`, `POST .../email/confirm` `{"userId", "email", "code"}` | Email a link to the new address; change it, or confirm the address of a new account, with the values in the link, without a token |
| `POST /api/account/security/authenticator` `{"password"}`, `POST .../two-factor` `{"code", "password"}` | Key for an authenticator app; turn two-step sign-in on with a code from it. Answers with recovery codes and new tokens |
| `DELETE /api/account/security/two-factor`, `POST .../recovery-codes` `{"password"}` | Turn it off, which answers with new tokens; replace the recovery codes |
| `GET /api/account/security/personal-data`, `DELETE /api/account/security` `{"password"}` | What is stored about the account; delete it |
| `POST /api/auth/register`, `POST /api/auth/login` `{"email": "...", "password": "..."}` | Account; access token for an hour and refresh token. With two-step sign-in also `code` or `recoveryCode`; without one the answer is 401 with the `reason` `code-required`, or `code-wrong` |
| `POST /api/auth/refresh` `{"refreshToken": "..."}` | New tokens, without the password |
| `POST /api/auth/logout` | End this sign-in, with all its tokens |
| `POST /api/auth/forgot-password` `{"email": "..."}`, `POST /api/auth/reset-password` `{"email", "code", "password"}` | Email a link; set the new password with the code in it |
| `POST /api/orders` | Order a cart, as a guest or with a token. With `expectedTotal` and `expectedAmountDue` (after credit), only at that price. |
| `/api/tags` | Read, and for owners create, change and delete |
| SignalR hub `/api/hubs/orders` | For owners: `OrderPlaced` `{"orderId", "customerName", "total"}` for every new order. A WebSocket takes the token as `?access_token=`; the connection closes when the token expires |
| `GET /images/...`, `GET /uploaded_files/...` | Pictures and documents, without a token |
| `GET`, `POST /api/manage/{section}`, `GET`, `PUT`, `DELETE /api/manage/{section}/{id}` | What the management area edits, 50 per page (`?page=`; `?q=` searches products, orders and customers). Sections such as `products`, `shop-categories` or `blog-posts`; further actions are next to them in `Controllers/Manage`. Customers can only be read and changed. `offers/templates` has the ready-made offers |
| `PUT /api/manage/products/{id}/stock` `{"stock": 12, "expected": 10}` | Set the stock if it still is the expected one; null means not counted |
| `POST /api/manage/orders/{id}/steps` `{"step": "Send"}` | `Send`, `Deliver`, `Cancel`, `AcceptReturn` or `RefuseReturn`; an order lists the possible `steps` |
| `POST /api/manage/uploads` (form field `file`) | A picture (JPG, PNG, GIF, WebP, AVIF, at most 10 MB) for those items; answers with its `name` and `url`. In a picture field null keeps the stored one and an empty text takes it away |

Cart requests need no token, but with one they include the offers for that customer. Send the token as `Authorization: Bearer <accessToken>`. Refused requests answer with "problem details"; the text in
`detail` or `errors` can be shown to the user.

Look at a change in a separate shop with demo data, next to your own: `scripts/preview.sh up`, then `down`.

### With Claude Code

The repository tells the agent what it needs in small pieces, each loaded only when it matters:

| File | Purpose |
|---|---|
| `CLAUDE.md` | Rules, commands and where to look; always loaded |
| `CONTEXT.md` | What the shop is, who uses it, what its words mean, what is going on now |
| `MEMORY.md` | Decisions and lessons that the code does not show |
| `backend/`, `backend/tests/`, `frontend/CLAUDE.md` | What to know there; loaded when it works there |
| `.claude/skills/` | Steps for any change, for migrations and for browser checks |
| `.claude/hooks/containers-only.sh` | Refuses a local `dotnet` or `node`; tested by `scripts/test-hooks.sh` |
| `scripts/` | The same checks for people and agents, with short output |

## Front end

`frontend/`: React, TypeScript and Tailwind CSS. Vite bundles it while the image is built; nginx serves the
files and forwards `/api` and pictures. How it looks and why is in `DESIGN.md`; colours and type sizes are in
`src/styles.css`. The typeface Commissioner, with Greek letters, comes with the shop.

`QueryCountTests` fails if a page starts to need more database queries as the shop grows (N+1).

## Upgrading from the version with the MVC shop

The container `web` is gone, and port 5080 with it. Start once with `docker compose up -d --build --remove-orphans`, or the old
one keeps running. Customers and owners sign in again at http://localhost:5082. `WEB_PORT` and `WEB_ADDRESS` in `.env` are no longer used.

## Upgrading from the .NET 5 version

- The database is now PostgreSQL with a new schema. Data from the old SQL Server database is not carried over.
- Set `SEED_OWNER_EMAIL` and `SEED_OWNER_PASSWORD`: visitors can no longer register as an owner.
- API clients must sign in as an owner to change tags.
- Open `backend/ShopProject.slnx`; it replaces `ShopProject.sln`.

## Todo

See [TODO.md](TODO.md).
