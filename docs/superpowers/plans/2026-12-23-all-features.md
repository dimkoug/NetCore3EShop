# All features, in waves

**Goal:** build the 349 open or partly done rows of "All features" in `TODO.md` (307 open, 42 partly), then merge `react-cms` to `master`.
This replaces the plan lost in the crash of 2026-12-23. It is new, not a copy.

**How each wave works**
- One branch `all/<name>` per bullet, merged into `react-cms` when `scripts/check.sh` passes. Migrations are merged one at a time.
- Failing test first, containers only, browser check on `scripts/preview.sh`, then tick the rows in `TODO.md`.
- Push `react-cms` after each merge, so a crash cannot lose finished work again.
- Each wave gets its own detailed task list just before it starts.

**Waves**
1. **Base**
   - `all/catalogue`: SKU, units, brand pages, media, collections, comparison, lifecycle, imports (1)
   - `all/orders`: timeline, partial returns, exchanges, order editing, quick reorder, idempotency key (4, 6)
   - `all/admin`: roles and permissions, audit log, feature flags, dashboard, consent (9, 17)
   - `all/events`: shopping events with pseudonymous ids and a retention period (15); early, because later waves need the data
2. **Money:** tax classes, price lists, currencies, price history, gift cards, stacking rules (2), invoices and credit notes (6)
3. **Stock and delivery:** stock ledger, reservations, warehouses, suppliers, purchase orders (7), zones, pickup, slots, split shipments (8)
4. **Finding and content:** facet counts, typos, synonyms, search statistics (3), SEO, sitemap, page builder, campaigns, translations (11)
5. **Customers and companies:** segments, support tickets, several wish lists (9), company accounts, quotes, approvals, credit limits (10)
6. **Figures:** dashboards, exports, scheduled reports, alerts (14)
7. **Machine learning:** a separate service with a fallback when it is down; simple statistics first, trained models once there is enough real data (13, 16)
8. **Outside services:** payments, couriers, ERP, myDATA, social login (5, 8, 18), each behind an interface with a test double

**Needs you**
- Contracts and keys for payments, couriers, ERP and myDATA. Without them wave 8 stops at the interface and its test double.
- Several shops and SaaS (12) touches every table. I suggest leaving it out until you decide that you want to sell the shop as a service.
- Merge to `master` after every wave, or only after all of them? The plan assumes after all, as you asked on 2026-12-23.
