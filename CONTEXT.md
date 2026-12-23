# Context

What this project is and the words it uses, for someone who sees it for the first time. How it is built is in
`architecture.md`, how to run it in `README.md`, why it became this way in `MEMORY.md`.

## The shop

Customers look for products, fill a cart and order, with an account or as a guest. They pay by bank transfer or cash on
delivery; the shop only records the choice. Offers lower prices, and customers earn points and credit. Owners manage
products, orders, customers, offers and content, and hear of a new order at once.

It began as a .NET 5 shop with server-rendered pages and is now .NET 11 with a REST API and one React app for customers and
owners.

## Who uses it

| Person | Can do |
|---|---|
| Visitor | Browse, fill a cart, order as a guest |
| Customer (role `Client`) | The same, plus points, credit, vouchers and own account data |
| Owner (role `Owner`) | Everything in the management area. Only the migrator creates the first owner |

## Words

| Word | Meaning |
|---|---|
| Department | A category at the top level. The front page shows those with something to sell, and a search can stay in one |
| Lowest category | A category with none below it. Only these can hold products |
| Category closure | A table with every pair of a category and one above it. The database keeps it up to date |
| Feature, feature value | A property such as Colour, and one of its values such as Red. The code says `FeatureAttribute` |
| Featured product | Marked by the owner. Shown on the front page, filled up with the first others |
| Offer | A rule that lowers a price or gives something. It has a type, conditions and a way to be activated |
| Status, step | Where an order is, and what the owner can do with it next. Cancelled and returned orders are kept, but undone |
| Variant, main product | The same thing in another colour or size, and the one of them that lists show |
| Review | Stars and a text from a customer who received the product. Public only after the owner approved it |
| Stock | Pieces that can be sold. Null means the product is not counted and can always be ordered |
| Loyalty level | A group such as Gold that customers belong to while they spend enough within a year |
| Voucher | A code for one offer that works once |
| News (`WantsNews`) | Emails about offers, vouchers, birthdays and left carts, which a customer has to choose |
| Total, amount due | What the order costs; what is left of it after credit. An order needs both to be what the customer saw |
| Visitor's cart, saved cart | The first is found by a random id in the browser; the second belongs to an account. Signing in adds the first to the second |
| Points, credit | Points are earned and spent on offers; credit is money the shop owes the customer |
| Published, deleted | Customers see only what is published and not deleted. Some lists of owners show the rest too |
| Outbox | Table of emails still to be sent. An order and its email are saved together, so none is lost |
| Section | One kind of thing in the management area, such as brands. In the API: `/api/manage/{section}` |
| Session (API) | One sign-in. All its tokens carry the same id, so it can be ended |

## What is going on now

Shop and management have moved to one React app behind nginx, with `ShopProject.Api` as the only backend. The server-rendered
MVC project is gone. The plan was `docs/superpowers/plans/2026-12-22-react-everywhere.md`, the branch is `react-cms`.

| Part | State on 2026-12-23 |
|---|---|
| API for managing everything, accounts, live orders, emails, pictures | Done |
| Shop in React with the new look, front page, checkout | Done |
| Management area in React (`/manage`) | Done |
| Public pages for blog, events, press releases and offers | Done |
| Account pages in React | Done |
| Removal of the MVC project | Done |
| Final review, trial update of a shop from `master` | Done |
| Merge to `master`, push | Done |
| Rebuild of the user's shop | Waits for the user |

New features after that are in `TODO.md`, with a list of what is done, partly done and open.
