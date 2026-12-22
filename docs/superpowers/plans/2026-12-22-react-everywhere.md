# React for Shop and Management Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** One React app served by nginx for customers and owners, with `ShopProject.Api` as its only backend, and no MVC project.

**Architecture:** The API gets an owner-only area `/api/manage/...` on top of the existing application services (`ICrudService<T>`, `IOwnerList<T>`, `IProductCatalog`, ...). The React app gets a lazily loaded area `/manage`, in which most sections are a description of their fields for one generic list and form. MVC keeps working until the last task removes it.

**Tech Stack:** .NET 11 Web API, SignalR, PostgreSQL 19; React 19, React Router 8, TypeScript, Tailwind 4, Vitest; nginx.

**Spec:** this file; the user's decisions were "for both public pages and cms pages use react with nginx and .net core rest" and "for css use tailwind css and redesign".

## Global Constraints

- Test first: every behaviour starts with a test that was seen failing. Containers only: never a local `dotnet`, `node` or `npm`; use `scripts/check.sh`, `scripts/check.sh <TestClass>`, `scripts/check.sh frontend`.
- Never touch the running Compose project `netcore-eshop` or its database, and never read `.env`. Browser checks use `scripts/preview.sh`, always followed by `scripts/preview.sh down`.
- Every `/api/manage` endpoint needs `[Authorize(Roles = Roles.Owner)]`: 401 without a token, 403 for a customer. React hiding a page is never the protection.
- A broken rule answers 400 problem details with the text of the `DomainException` in `detail`; validation errors are in `errors`. Forms show both.
- Controllers contain no business rules and no database queries. Lists are paged on the server.
- nginx sends `default-src 'self'`: no inline scripts or styles, nothing from other sites.
- Styles are Tailwind CSS only: utilities and the tokens and components of Task 4. No Bootstrap, no other CSS framework, no component library.
- Texts and comments are short, plain English; comments say why. Follow the style of the neighbouring files.
- New npm packages only where the task names them; pin through `package-lock.json`, created inside a container.
- Do not push. Commit on branch `react-cms`; messages end with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.
- MVC pages and their tests keep working until Task 10.

## Review Focus

- An owner's session ends while a form is open: the form keeps what was typed and says to sign in again (Task 5).
- A server refuses a save: the text appears at the form, nothing is lost, a second click cannot save twice (Task 5).
- An edit form is saved without choosing new pictures: the existing ones stay (Tasks 1 and 6).
- Text from content or customers contains HTML: it is shown as text (Tasks 6 and 8).
- An uploaded file is not a picture, is too large, or has a name with a path: refused with a clear text (Task 1).

---

### Task 1: Management API for all sections

**Files:** Create `backend/ShopProject.Api/Controllers/Manage/ManageController.cs` (generic base), `ManageSections.cs` (one small class per section), `ManageCategoriesController.cs`, `ManageOffersController.cs`, `ManageCustomersController.cs`, `UploadsController.cs`. Modify `ShopProject.Api/Program.cs`, `docker-compose.yml` (the `api` service also mounts `uploads` at `/app/wwwroot/uploaded_files`). Test: `backend/tests/ShopProject.IntegrationTests/ManageApiTests.cs`.

**Interfaces (Produces):** all below `/api/manage`:
- For each section `orders offers products shop-categories brands features feature-attributes tags blog-posts blog-categories events event-locations appointments press-releases banners media`: `GET /{section}?page=1&q=` → `{ items, totalCount, page, totalPages }`, 50 per page, items are the existing models of `Application/Models`; `GET /{section}/{id}`; `POST /{section}` → 201 `{ id }`; `PUT /{section}/{id}` → 204; `DELETE /{section}/{id}` → 204. Unknown id: 404. `q` searches products by title and orders by name, email or number, through the services MVC uses; other sections ignore it.
- `GET /{section}/options` → `[{ id, title }]` for `brands tags features event-locations blog-categories shop-categories`; shop categories in tree order with an extra `lowest: boolean`. `GET /products/options?q=` and `/customers/options?q=` → at most 20; both also take `ids=1&ids=2` to look up titles (customers: the email).
- `GET /shop-categories/tree` → nested `{ id, title, published, deleted, children }`; `POST /shop-categories/{id}/move` `{ parentId, siblings }` → 204, through `ICategoryArranger`.
- `POST /products/{id}/attributes` `{ featureAttributeId }`, `DELETE /products/{id}/attributes/{featureAttributeId}` → 204.
- `GET /offers/{id}/vouchers`, `POST /offers/{id}/vouchers` `{ count }`.
- `GET /customers?page=&q=`, `GET /customers/{id}`, `PUT /customers/{id}`: what `CustomersController` of MVC offers; no create or delete.
- `POST /uploads` multipart field `file` → `{ name, url }`. Only jpg, jpeg, png, gif, webp, avif, at most 10 MB, and the content has to start like such a picture. No SVG: it can contain scripts. `Hero`, `ImagePath`, `MediaPath` of pictures and `NewMedia` in a save must be plain names of stored files (existing values may stay as they are).

- [ ] Failing tests: for every section (theory over all 16) 401 without token, 403 as client, list + get + unchanged PUT as owner leaves the row equal (compare with the approach of `AdministrationTests.Owner_can_save_an_unchanged_edit_form`); create, change, delete for `brands`; `DomainException` text in `detail` for a product in a parent category; category move and stale move; options; voucher creation; upload accepts a PNG and refuses an SVG, a text file named `.png` and `../x.png`; `PUT` of a product with `hero: null` and `newMedia: []` keeps its pictures; enums travel as names.
- [ ] Implement, `scripts/check.sh`, commit.

### Task 2: Accounts in the API

**Files:** Modify `Controllers/AuthController.cs`, `Controllers/AccountController.cs`; create `Controllers/AccountSecurityController.cs`. Test: `backend/tests/ShopProject.IntegrationTests/ApiAccountTests.cs`.

**Interfaces (Produces):**
- `POST /api/auth/login` `{ email, password, code?, recoveryCode? }`. With a right password but two-step sign-in on and no code: 401 problem details with extension `reason: "code-required"`; wrong code: 401 `reason: "code-wrong"`, and it counts towards the lockout. Everything else stays 401 without a reason, so nobody learns whether an account exists.
- `GET /api/account` additionally answers `email` and `roles: string[]`.
- `/api/account/security`: `GET` → `{ twoFactor: boolean, recoveryCodesLeft: number }`; `PUT /password` `{ currentPassword, newPassword }`; `POST /email` `{ newEmail, password }` sends a link `/confirm-email#userId=&email=&code=` to the new address, `POST /email/confirm` `{ userId, email, code }` without sign-in changes email and user name; `POST /authenticator` `{ password }` → `{ sharedKey, uri }`, refused while two-step sign-in is on; `POST /two-factor` `{ code, password }` → `{ recoveryCodes }`; `DELETE /two-factor` `{ password }`; `POST /recovery-codes` `{ password }` → `{ recoveryCodes }`; `GET /personal-data`; `DELETE /` `{ password }`.
- Changing the password or turning two-step on or off ends the other sign-ins at once, access tokens included; the current one gets new tokens in the answer of that request, in the same shape as login. Same limits, warning emails and rules as the MVC pages under `Areas/Identity/Pages/Account/Manage`; read those first.

- [ ] Failing tests for each line above, including lockout by wrong codes, one-time use of recovery codes, and that a stolen token alone cannot change the email, turn two-step on or off, or replace the key of the authenticator (the password is needed).
- [ ] Implement, `scripts/check.sh`, commit.

### Task 3: Live orders, emails and pictures from the API

**Files:** Copy `OrderBroadcaster` and `OrdersHub` from `ShopProject.MVC/Notifications` to `ShopProject.Api/Notifications` and `wwwroot/images` to `ShopProject.Api/wwwroot/images` (MVC keeps its own until Task 10 deletes them); move `EmailWorker` to the API; modify both `Program.cs`, `docker-compose.yml`, `frontend/nginx.conf`. Test: `OrderNotificationTests.cs`, `EmailTests.cs`, `ApiAndSeedTests.cs`.

**Interfaces (Produces):** hub `/api/hubs/orders`, owners only; accepts the bearer token as `access_token` in the query for this path only. nginx forwards it with WebSocket upgrade and takes `/images/` and `/uploaded_files/` from `api`. It accepts bodies up to 11 MB below `/api/`, so that a 10 MB picture gets through and a larger one gets the API's own text where possible. MVC pages still show pictures and live messages during the transition: `web` runs its own broadcaster, but only `api` sends emails.

- [ ] Failing tests: an owner connected to the API hub hears of an order placed in either shop, also after the database connection broke (as the existing tests do); a client and an ended session cannot connect; emails are sent by the API exactly once with both apps running; `/images/placeholder.svg` and an uploaded file come from the API with `nosniff`.
- [ ] Implement, `scripts/check.sh`, `docker compose config -q`, commit.

### Task 4: Redesign with Tailwind CSS

**Files:** Modify `frontend/src/styles.css`, all of `frontend/src/components` and `frontend/src/pages`, `index.html`; create `frontend/src/ui/` (`Button.tsx`, `Field.tsx`, `Dialog.tsx`, `Badge.tsx`, `Table.tsx`, `Pager.tsx`, `EmptyState.tsx`, `PageHeader.tsx`) and `frontend/DESIGN.md`. Test: `frontend/tests/ui.test.tsx`; `shop.test.tsx` keeps passing.

A new look for the customer shop that the management area can share, visibly different from the dark green header, yellow price labels and shelves of today. Use the skill `frontend-design:frontend-design` for the direction and avoid the usual template look.

- Tokens (colours, type scale, spacing, radius, shadow) once in `@theme` of `styles.css`; light and dark follow `prefers-color-scheme`. Fonts are served by the shop itself and have Greek letters.
- Shop: header with search, category menu that works for one to four levels and links every lowest category, product cards, product page, cart, the checkout steps, account pages. Management variant: denser, side menu, tables that become cards at 390 px.
- `DESIGN.md`, at most one page: the idea in two sentences, the tokens, when to use which component, what to avoid.

**Interfaces (Produces):** `Button` (`variant: "primary" | "secondary" | "quiet" | "danger"`, `busy?: boolean`), `Field` (`label`, `help?`, `error?`, connects them with the input), `Dialog` (native `<dialog>`, `title`, `onClose`), `Badge` (`tone: "neutral" | "good" | "warning" | "bad"`), `Table`, `Pager` (keeps the other values of the address), `EmptyState`, `PageHeader` (`title`, `actions?`).

- [ ] Failing tests for behaviour: `Field` connects label, help and error; `Dialog` closes with Escape and gives the focus back; `busy` blocks a second click; `Pager` keeps the search; the menu links lowest categories on every level.
- [ ] Implement. Contrast at least 4.5:1 for text in light and dark, visible focus, respects `prefers-reduced-motion`, no sideways scrolling at 390 px.
- [ ] Look at every page in a real browser (skill `check-in-browser`) at 390 and 1280 px, light and dark; save the screenshots outside the repository, name the folder in the report. `scripts/check.sh`, commit.

### Task 4b: The new look, with Amazon's structure

The user rejected the look of Task 4 and approved a mockup after amazon.com's structure in the shop's own colours. The components and behaviour of Task 4 stay. New: front page at `/`, list at `/products`, `GET /api/home`, buy box, search within a department. Details are in the task's brief; the lasting description is `frontend/DESIGN.md`.

- [ ] Failing tests, implementation, browser check, commit.

### Task 5: Management area in React with generic sections

**Files:** Create `frontend/src/manage/ManageApp.tsx` (layout, menu, routes), `sections.ts` (descriptions), `ListPage.tsx`, `FormPage.tsx`, `fields.tsx`, `manageApi.ts`; modify `App.tsx`, `shop.tsx`, `components/Header.tsx`, `pages/AccountPages.tsx`, `nginx.conf` only if needed. Test: `frontend/tests/manage.test.tsx`, `frontend/tests/fakeManageApi.ts`.

**Interfaces (Produces):**
```ts
type Field = { name: string; label: string; help?: string; required?: boolean; showWhen?: (v: Values) => boolean } & (
  | { kind: "text" | "textarea" | "number" | "money" | "checkbox" | "datetime" }
  | { kind: "select"; options: string | { value: string; label: string }[]; multiple?: boolean }  // string: path of an options endpoint
  | { kind: "picker"; source: "products" | "customers"; multiple?: boolean }
  | { kind: "picture"; } | { kind: "pictures"; });
interface Section { path: string; title: string; singular: string; group: "Sales" | "Catalogue" | "Content";
  columns: { name: string; label: string }[]; fields: Field[]; defaults: Values; canAdd?: boolean; search?: boolean;
  List?: ComponentType; Extra?: ComponentType<{ id: number; reload: () => void }> }
```
Addresses: `/manage`, `/manage/{path}?page=&q=`, `/manage/{path}/new?field=value`, `/manage/{path}/{id}`. The shop's session gains `roles`; the header shows "Manage shop" to owners. Sign-in asks for the code when `reason` is `code-required`, with a way to use a recovery code. `/manage` is a separate chunk (`React.lazy`). All of `fields.tsx` works here, `picker` and `picture` included.

- [ ] Failing tests: a customer and a visitor do not get the area; an owner with two-step signs in; list with pages and search in the address; add, change and delete with confirmation in the page (no `window.confirm`); refused save keeps what was typed and shows the text; expired session on save keeps what was typed; double click saves once; leaving a changed form asks first; sections `brands tags event-locations appointments media banners press-releases blog-categories blog-posts events` each open list and form.
- [ ] Implement with the components of Task 4; usable by keyboard and at 390 px. `scripts/check.sh frontend`, commit.

### Task 6: Catalogue in React

**Files:** Create `frontend/src/manage/CategoryTree.tsx`, `ProductAttributes.tsx`; modify `sections.ts`, `package.json` (add `sortablejs` 1.15.7 and `@types/sortablejs`). Test: `frontend/tests/catalogue.test.tsx`.

Same behaviour as the MVC page (`Views/ShopCategories/Manage.cshtml`, `wwwroot/js/category-tree.js`): drag by the handle within a level and to another parent, up and down buttons that keep the focus, a move is shown at once and goes back with the server's text if refused, no layout jump when a drag starts, "Add below", badges for hidden ones. React must stay the owner of the DOM: after a drop, put the element back where SortableJS took it and change the state.

- [ ] Failing tests for tree, buttons, refusal, stale page, signed out; product form offers only `lowest` categories, keeps pictures, adds and removes attributes through feature → value selects; features and feature values.
- [ ] Implement, then check dragging in a real browser as in `.claude/skills/check-in-browser/SKILL.md`. `scripts/check.sh`, commit.

### Task 7: Sales in React

**Files:** Create `frontend/src/manage/OrderContent.tsx`, `LiveOrders.tsx`, `OfferTemplates.tsx`, `Vouchers.tsx`; modify `sections.ts`, `package.json` (add `@microsoft/signalr`). Test: `frontend/tests/sales.test.tsx`.

Orders (search, contents read-only as in `Views/Orders/ManageDetail.cshtml`), customers, offers with the fields, labels, help texts and conditions of `Views/Offers/_Fields.cshtml` and `offer-form.js`, all templates of `ShopProject.MVC` `OfferTemplates` (as links that prefill the form), vouchers. Everywhere in `/manage` a message with a link appears when an order arrives; it reconnects by itself and announces nothing twice.

- [ ] Failing tests for each, including that a customer name with HTML is shown as text, and that hidden conditions of an offer are not sent. Implement, `scripts/check.sh`, commit.

### Task 8: Public content pages

**Files:** Create `backend/ShopProject.Api/Controllers/ContentController.cs`, `frontend/src/pages/ContentPages.tsx`, `PrivacyPage.tsx`; modify `App.tsx`, `Header.tsx`. Test: `backend/tests/ShopProject.IntegrationTests/ContentApiTests.cs`, `frontend/tests/content.test.tsx`.

**Interfaces:** `GET /api/blog?page=&categoryId=`, `/api/blog/{id}`, `/api/blog/categories`, `/api/events?page=` (upcoming first), `/api/events/{id}`, `/api/press-releases?page=`, `/api/press-releases/{id}`, `/api/offers` (running, for everyone, title, description, end; never codes, groups or customers), `/api/banners?location=`. 12 per page, filtered in the database, only published and not deleted. Pages `/blog`, `/blog/:id`, `/events`, `/events/:id`, `/press`, `/press/:id`, `/offers`, `/privacy` (text of `Views/Home/Privacy.cshtml`), linked in the footer; blog, events and offers also in the header. Banners of the home location above the products.

- [ ] Failing tests: hidden and deleted content is absent from lists and 404 by id; `/api/offers` does not contain a coupon code or an offer for a group; query count does not grow with the number of posts; descriptions with HTML are shown as text; pages, empty lists, unknown ids.
- [ ] Implement, `scripts/check.sh`, commit.

### Task 9: Account pages in React

**Files:** Create `frontend/src/pages/SecurityPages.tsx`; modify `AccountPages.tsx`, `App.tsx`. Test: `frontend/tests/security.test.tsx`.

On Task 2: password with the strength meter, email with confirmation page `/confirm-email`, two-step sign-in with QR code (add `qrcode.react`) and typed key, recovery codes shown once with copy, download of personal data, deleting the account with the password. An owner without two-step sees a hint in `/manage`.

- [ ] Failing tests for each flow and its refusals. Implement, `scripts/check.sh frontend`, commit.

### Task 10: Remove the MVC project

**Files:** Delete `backend/ShopProject.MVC`, `backend/tests/frontend`; modify `ShopProject.slnx`, `docker-compose.yml` (service `web` goes; volume `uploads` stays at `api`), `.env.example`, `backend/Dockerfile`, `backend/tests/*`, `scripts/*`, `README.md`, `architecture.md`, `TODO.md`, `CONTEXT.md`, `MEMORY.md`, all `CLAUDE.md` files and skills.

- [ ] Go through every MVC test (`StorefrontTests AdministrationTests AccountSecurityTests RegistrationTests CartMergeTests RestartTests ErrorPageTests FrontendTests ContentPolicyTests QueryCountTests CategoryClosureTests OfferTests EmailTests RequestLimitTests`): keep each rule by testing it through the API or React first; delete a test only if its subject is gone. List every deleted test with the reason in the report.
- [ ] Move what React and the API still need, delete the project and all unused scripts, `grep -ri "mvc\|5080"` finds only history. The React shop keeps port 5082.
- [ ] `scripts/check.sh`; `scripts/preview.sh` and a browser walk: buy as guest, register, owner signs in, adds a product with a picture, drags a category, sees an order arrive live. Commit.
