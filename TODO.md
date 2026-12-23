# Remaining tasks

First the work that is going on and what is planned next, then the complete list of features for later.

## Now: the move to React

One React app for shop and management, with the API as the only backend. Details: `docs/superpowers/plans/2026-12-22-react-everywhere.md`.

- [x] API for managing everything
- [x] Accounts in the API
- [x] Live orders, emails and pictures from the API
- [x] New look with Tailwind CSS, front page
- [x] Management area: frame, sign-in and the ten simple sections
- [x] Management area: products, category tree, features
- [x] Management area: orders, offers, customers, live messages
- [x] Public pages for blog, events, press releases and offers, with their API
- [x] Account pages: password, email, two-step sign-in, personal data
- [x] Remove the MVC shop
- [x] Final review, with a trial update of a shop from `master` that has orders, carts and pictures
- [x] Merge to `master` and push
- [ ] Rebuild the shop

## Offers

- [x] Email customers about abandoned carts, birthdays and vouchers
- [x] Give loyalty groups such as Gold automatically, for example by yearly spend
- [x] Confirm email addresses, so that referral rewards cannot be earned with made-up accounts
- [x] A form for special prices per product

## Shop

- [ ] Card payments: bank transfer and cash on delivery are only recorded with the order
- [ ] Set a real mail server in `.env` before opening the shop; until then emails only show at http://localhost:5083
- [x] Delete carts of visitors who never came back (after 90 days without a change)
- [ ] Write the privacy policy before opening the shop: `/privacy` only says that there is none yet
- [x] The category menu leaves out categories that are not published or are deleted, and all below them

## After the move to React, in this order

- [x] Finding products: sorting, filters for price and brand, suggestions while typing
- [x] Orders: "Your orders", order status, cancelling and returns
- [x] Stock: counted per product, taken by orders and put back when they are cancelled or returned
- [x] Saved addresses: kept at checkout, chosen for the next order, deleted on the account page
- [x] Reviews with stars from buyers, approved by the owner
- [x] Wish list, save for later, recently viewed, "bought together"
- [x] Variants: one product page with a choice of colour and size
- [ ] Card payments (see above): needs a contract with a payment provider first

## Security

- [x] Require two-step sign-in for owners

## Operations

- [ ] See whether the .NET apps still crash (exit code 139). The dump of 2026-12-22 shows a fault inside .NET 11.0.1: the
      background thread of tiered compilation was inlining a method (`CEEInfo::getArgType`,
      `ClassLoader::LoadTypeDefOrRefThrowing`). `DOTNET_TieredCompilation=0` in `docker-compose.yml` removes that thread,
      but it is not proven to cure the fault. Report it to dotnet/runtime if it returns, and try without the setting
      after an update of .NET

# All features

Being built since 2026-12-23, in waves: `docs/superpowers/plans/2026-12-23-all-features.md`.

The complete wish list, checked against the code on 2026-12-23. ✅ done, 🟡 partly, ⬜ open.
"Partly" says what is there; the rest of the row is still open.

| | Area | ✅ Done | 🟡 Partly | ⬜ Open |
|---|---|---|---|---|
| 1 | [Core e-commerce features](#1-core-e-commerce-features) | 1 | 9 | 3 |
| 2 | [Pricing and promotions](#2-pricing-and-promotions) | 23 | 5 | 5 |
| 3 | [Search and product discovery](#3-search-and-product-discovery) | 0 | 3 | 9 |
| 4 | [Shopping cart and checkout](#4-shopping-cart-and-checkout) | 5 | 5 | 4 |
| 5 | [Payment management](#5-payment-management) | 0 | 1 | 11 |
| 6 | [Order management system (OMS)](#6-order-management-system-oms) | 1 | 3 | 11 |
| 7 | [Inventory and warehouse management](#7-inventory-and-warehouse-management) | 0 | 1 | 14 |
| 8 | [Shipping and logistics](#8-shipping-and-logistics) | 0 | 1 | 11 |
| 9 | [Customer management and CRM](#9-customer-management-and-crm) | 3 | 3 | 8 |
| 10 | [B2B e-commerce](#10-b2b-e-commerce) | 0 | 1 | 14 |
| 11 | [CMS and marketing](#11-cms-and-marketing) | 1 | 4 | 10 |
| 12 | [Multi-store and SaaS capabilities](#12-multi-store-and-saas-capabilities) | 0 | 0 | 14 |
| 13 | [Machine Learning features](#13-machine-learning-features) | 0 | 1 | 111 |
| 14 | [Analytics and business intelligence](#14-analytics-and-business-intelligence) | 0 | 0 | 15 |
| 15 | [ML data collection](#15-ml-data-collection) | 0 | 0 | 19 |
| 16 | [MLOps platform](#16-mlops-platform) | 0 | 0 | 22 |
| 17 | [Administration and security](#17-administration-and-security) | 0 | 5 | 12 |
| 18 | [External integrations](#18-external-integrations) | 0 | 0 | 14 |
| | **All 383** | **34** | **42** | **307** |

## 1. Core e-commerce features

| | Module | Features | In the shop today |
|---|---|---|---|
| 🟡 | Product management | Simple, configurable, bundled, digital and subscription products | Simple products only |
| ✅ | Categories | Unlimited nested categories, closure table, multiple category assignments |  |
| 🟡 | Brands | Brand pages, logos, descriptions, manufacturer information | Names only |
| 🟡 | Attributes | Dynamic attributes, attribute groups, units of measurement | Features with values; no groups or units |
| 🟡 | Variants | Size, color, material, SKU, variant-specific prices and stock | All but SKU |
| 🟡 | Product media | Multiple images, videos, documents, 360° views | Several pictures |
| 🟡 | Product relationships | Related products, accessories, alternatives, cross-selling, up-selling | One kind: "goes well with" |
| ⬜ | Product comparison | Dynamic specification comparison |  |
| 🟡 | Product collections | Manual and rule-based collections | By hand, with tags and featured products |
| 🟡 | Product reviews | Ratings, verified purchases, images, moderation | All but images |
| ⬜ | Product imports | CSV, Excel, XML, JSON and API imports |  |
| ⬜ | Digital products | Downloads, software licenses, activation keys |  |
| 🟡 | Product lifecycle | Draft, published, discontinued, archived, scheduled publication | Published, hidden, deleted |

## 2. Pricing and promotions

| | Module | Features | In the shop today |
|---|---|---|---|
| 🟡 | Pricing | Retail, wholesale, cost, recommended retail price | One retail price |
| 🟡 | Price lists | Customer-specific, group-specific, store-specific | Special prices for customers or groups, through offers |
| ✅ | Tier pricing | Quantity-based discounts | Offers in steps by quantity |
| ⬜ | Dynamic pricing | Rule-based and ML-assisted pricing |  |
| ⬜ | Multi-currency | Exchange rates, currency conversion, rounding |  |
| ⬜ | Tax management | VAT, tax classes, country-specific taxation |  |
| ✅ | Coupons | Fixed amount, percentage, free shipping |  |
| ⬜ | Gift cards | Physical and digital gift cards | Vouchers activate an offer, but hold no money |
| ✅ | Loyalty | Points, rewards, membership levels | Points, credit, and levels by the spend of a year |
| 🟡 | Promotion engine | Conditions, actions, priorities, exclusions | Conditions, audiences and actions; the order of offers is fixed |
| ⬜ | Price history | Historical prices and applicable lowest-price disclosures |  |
| 🟡 | Flash sales | Scheduled offers, countdowns, limited quantities | Start, end and limited uses; no countdown |

Supported offer types:

- [x] Percentage discount
- [x] Fixed amount discount
- [x] Buy X, get Y free
- [x] Buy X, get Y with discount
- [x] Buy one, get one free
- [x] Bundle discount
- [x] Category discount
- [x] Brand discount
- [x] Quantity discount
- [x] Cart value discount
- [x] Free shipping
- [x] Cheapest product free
- [x] First-order discount
- [x] Customer group discount
- [x] Personalized discount
- [x] Loyalty discount
- [x] Cashback
- [x] Progressive discount
- [x] Time-based discount
- [x] Payment method discount
- [ ] Coupon stacking and exclusion rules: fixed rules, the owner cannot change them

## 3. Search and product discovery

| | Feature | Description | In the shop today |
|---|---|---|---|
| 🟡 | Full-text search | Product names, descriptions, SKUs and attributes | Title, description, brand and category |
| 🟡 | Autocomplete | Products, brands, categories and search terms | Products and categories |
| 🟡 | Faceted search | Dynamic filters with product counts | Filters by feature, brand and price, without counts |
| ⬜ | Typo tolerance | Spelling correction |  |
| ⬜ | Synonyms | Equivalent product terminology |  |
| ⬜ | Semantic search | Search by meaning rather than exact keywords |  |
| ⬜ | Visual search | Find products using uploaded images |  |
| ⬜ | Natural language search | Example: “Gaming laptop under €1,500 with 32 GB RAM” |  |
| ⬜ | Search ranking | Relevance, popularity, availability and personalization |  |
| ⬜ | Search analytics | Search terms, zero-result searches, conversions |  |
| ⬜ | Trending searches | Automatically detected popular queries |  |
| ⬜ | Saved searches | Notifications for matching products |  |

## 4. Shopping cart and checkout

| | Module | Features | In the shop today |
|---|---|---|---|
| ✅ | Shopping cart | Guest and authenticated carts |  |
| ✅ | Cart merging | Anonymous cart merged after login |  |
| ✅ | Cart persistence | Cross-device synchronization |  |
| 🟡 | Cart calculations | Discounts, taxes, shipping, rounding | Everything but taxes |
| ⬜ | Stock reservation | Temporary inventory reservation |  |
| 🟡 | Checkout | Single-page and multi-step checkout | In steps |
| ✅ | Guest checkout | Purchase without registration |  |
| 🟡 | Address management | Billing and shipping addresses | Saved delivery addresses |
| ✅ | Cart recovery | Abandoned cart notifications | An email to customers with an account, and an offer |
| ⬜ | Saved carts | Multiple saved shopping carts | One per account |
| ⬜ | Quick reorder | Reorder previous purchases |  |
| 🟡 | Checkout validation | Stock, prices, offers, delivery restrictions | Prices, offers and hidden products |
| ⬜ | Checkout recommendations | Personalized complementary products |  |
| 🟡 | Order protection | Idempotency and duplicate-order prevention | A cart can only be ordered once; no idempotency key |

## 5. Payment management

| | Module | Features | In the shop today |
|---|---|---|---|
| ⬜ | Payment gateways | Multiple PSP integrations |  |
| 🟡 | Payment methods | Cards, bank transfer, digital wallets, cash on delivery | Bank transfer and cash on delivery are recorded, nothing is charged |
| ⬜ | Installments | Installment-based payments |  |
| ⬜ | BNPL | Buy now, pay later |  |
| ⬜ | Payment authorization | Authorize, capture, void |  |
| ⬜ | Refunds | Full and partial refunds |  |
| ⬜ | Payment webhooks | Signature validation, retry handling |  |
| ⬜ | Payment reconciliation | PSP transactions matched with orders |  |
| ⬜ | Fraud detection | ML-based transaction risk scoring |  |
| ⬜ | Payment routing | Select gateway based on configurable rules |  |
| ⬜ | B2B credit | Credit limits and payment terms |  |
| ⬜ | Payment auditing | Transaction history and event logs |  |

## 6. Order management system (OMS)

| | Module | Features | In the shop today |
|---|---|---|---|
| 🟡 | Order lifecycle | Pending, confirmed, processing, shipped, delivered, cancelled | Received, sent, delivered, cancelled, returned |
| ✅ | State machine | Controlled order status transitions | `Order.Take` |
| ⬜ | Order splitting | Multiple shipments and warehouses |  |
| ⬜ | Backorders | Orders for unavailable products |  |
| ⬜ | Preorders | Orders for upcoming products |  |
| ⬜ | Order editing | Authorized order modifications |  |
| 🟡 | Returns | Return merchandise authorization (RMA) | The whole order, asked for by the customer and accepted by the owner |
| ⬜ | Refund management | Partial and full refunds |  |
| ⬜ | Exchanges | Product replacement workflows |  |
| ⬜ | Invoicing | Invoices, receipts, credit notes |  |
| ⬜ | ERP synchronization | Orders, customers, documents and payment status |  |
| ⬜ | Order timeline | Complete event history |  |
| ⬜ | Order tracking | Customer-facing shipment tracking |  |
| 🟡 | Manual orders | Orders created by sales representatives | The owner can enter one, without products |
| ⬜ | Order orchestration | Automated fulfillment workflows |  |

## 7. Inventory and warehouse management

| | Module | Features |
|---|---|---|
| ⬜ | Multi-warehouse | Stock per warehouse and location |
| ⬜ | Inventory ledger | Complete stock movement history |
| ⬜ | Available-to-promise | Available stock after reservations |
| ⬜ | Stock transfers | Warehouse-to-warehouse movements |
| 🟡 | Stock adjustments | Manual and automated corrections |
| ⬜ | Stock counting | Physical inventory reconciliation |
| ⬜ | Batch tracking | Batch numbers and expiration dates |
| ⬜ | Serial numbers | Individual product tracking |
| ⬜ | Safety stock | Minimum inventory thresholds |
| ⬜ | Replenishment | Automatic purchase recommendations |
| ⬜ | Demand forecasting | ML-based future sales predictions |
| ⬜ | Supplier management | Suppliers, costs and lead times |
| ⬜ | Purchase orders | Procurement workflows |
| ⬜ | Dead stock detection | Identify slow-moving inventory |
| ⬜ | Warehouse allocation | Optimal warehouse selection |

## 8. Shipping and logistics

| | Module | Features | In the shop today |
|---|---|---|---|
| ⬜ | Shipping zones | Country, region and postal code rules |  |
| 🟡 | Shipping methods | Courier, pickup, lockers, express delivery | Standard and express at fixed prices |
| ⬜ | Shipping calculation | Weight, dimensions, distance and order value |  |
| ⬜ | Courier integrations | Labels, tracking and shipment creation |  |
| ⬜ | Click and collect | Store pickup |  |
| ⬜ | Delivery scheduling | Customer-selected delivery slots |  |
| ⬜ | Split shipments | Multiple packages per order |  |
| ⬜ | Delivery prediction | ML-based estimated delivery dates |  |
| ⬜ | Route optimization | Optimized delivery routes |  |
| ⬜ | Shipping restrictions | Product-specific restrictions |  |
| ⬜ | Reverse logistics | Return shipments |  |
| ⬜ | Geospatial features | PostGIS-based distance and coverage calculations |  |

## 9. Customer management and CRM

| | Module | Features | In the shop today |
|---|---|---|---|
| ✅ | Customer accounts | Registration, authentication and profiles |  |
| ⬜ | Social login | OAuth and OpenID Connect |  |
| ✅ | Customer groups | Retail, wholesale, VIP and custom groups |  |
| 🟡 | Address book | Multiple billing and delivery addresses | Up to ten delivery addresses |
| 🟡 | Wishlist | Multiple wishlists | One per account |
| ⬜ | Favorites | Favorite products and brands |  |
| 🟡 | Notifications | Email, SMS, push and in-app | Emails about orders and the account; live messages for owners |
| ⬜ | Customer segmentation | Rule-based and ML-based segments |  |
| ⬜ | Customer lifetime value | Predicted future customer value |  |
| ⬜ | Churn prediction | Identify customers likely to stop purchasing |  |
| ⬜ | Customer support | Tickets, conversations and order history |  |
| ✅ | Loyalty management | Points, tiers and rewards | Points, credit and levels |
| ⬜ | Consent management | Marketing consent and GDPR preferences |  |
| ⬜ | Customer activity | Browsing, purchases and interactions |  |

## 10. B2B e-commerce

| | Module | Features | In the shop today |
|---|---|---|---|
| ⬜ | Company accounts | Multiple users per organization |  |
| ⬜ | Company hierarchy | Departments, branches and subsidiaries |  |
| ⬜ | Approval workflows | Purchase approval based on role and value |  |
| ⬜ | Credit limits | Customer-specific credit management |  |
| ⬜ | Payment terms | Net 30, Net 60, custom terms |  |
| ⬜ | Request for quotation | RFQ workflows |  |
| ⬜ | Quotation management | Create, negotiate and convert quotes |  |
| 🟡 | Contract pricing | Negotiated customer-specific prices | Special prices for chosen customers, through offers |
| ⬜ | Minimum quantities | MOQ and order value restrictions |  |
| ⬜ | Bulk ordering | SKU-based quick ordering |  |
| ⬜ | Purchase orders | Customer purchase order references |  |
| ⬜ | Restricted catalogues | Products visible to specific companies |  |
| ⬜ | Sales representatives | Customer account assignments |  |
| ⬜ | Account statements | Outstanding balances and invoices |  |
| ⬜ | ERP integration | Customer balances, credit and documents |  |

## 11. CMS and marketing

| | Module | Features | In the shop today |
|---|---|---|---|
| ⬜ | Page builder | Reusable content blocks |  |
| ⬜ | Landing pages | Campaign-specific pages |  |
| 🟡 | Blog | Articles, authors and categories | Articles and categories, with public pages; no authors |
| ✅ | Navigation | Dynamic mega menus | Menu made from the category tree |
| 🟡 | Banners | Scheduled and personalized banners | By place, but only "Top" is shown, on the front page; not scheduled |
| ⬜ | SEO | Metadata, canonical URLs, redirects, structured data |  |
| ⬜ | Sitemap | Automatic XML sitemap generation |  |
| 🟡 | Email marketing | Campaigns and automated sequences | Vouchers to all or a group, birthdays, left carts; no campaigns of the owner's own |
| ⬜ | Push notifications | Browser and mobile notifications |  |
| 🟡 | Affiliate marketing | Referral links and commissions | Referral codes with a reward |
| ⬜ | Product feeds | Shopping platforms and price comparison engines |  |
| ⬜ | A/B testing | Layouts, promotions and recommendations |  |
| ⬜ | Marketing attribution | Campaign and conversion tracking |  |
| ⬜ | Personalized content | Customer-specific homepage and offers |  |
| ⬜ | Multilingual content | Translations and localized URLs |  |

## 12. Multi-store and SaaS capabilities

| | Module | Features |
|---|---|---|
| ⬜ | Multi-tenancy | Isolated merchant data |
| ⬜ | Multi-store | Multiple storefronts per merchant |
| ⬜ | Custom domains | Independent domains and SSL |
| ⬜ | Shared catalogue | Products shared across stores |
| ⬜ | Store-specific catalogue | Visibility and pricing per store |
| ⬜ | Store themes | Custom branding and layouts |
| ⬜ | Tenant subscriptions | SaaS billing plans |
| ⬜ | Feature flags | Enable modules per subscription |
| ⬜ | Usage limits | Products, orders, users and storage quotas |
| ⬜ | Tenant onboarding | Automated store provisioning |
| ⬜ | Merchant dashboard | Individual store management |
| ⬜ | Marketplace | Optional multi-vendor functionality |
| ⬜ | Vendor commissions | Commission rules and settlements |
| ⬜ | Localization | Languages, currencies, taxation and time zones |

## 13. Machine Learning features

The ML layer should be a separate application domain, allowing models to be trained, evaluated and deployed independently of the core commerce engine. Recommendations, forecasting, search ranking and fraud detection are established ML applications in e-commerce.

### 13.1. Recommendation engine

| | Feature | Algorithm |
|---|---|---|
| 🟡 | Frequently bought together | Apriori, FP-Growth |
| ⬜ | Customers also bought | Collaborative filtering |
| ⬜ | Recommended for you | Matrix factorization, ALS |
| ⬜ | Similar products | Cosine similarity, embeddings |
| ⬜ | Personalized homepage | Hybrid recommendation model |
| ⬜ | Cart recommendations | Association rules |
| ⬜ | Personalized cross-selling | Collaborative filtering |
| ⬜ | Personalized up-selling | Gradient boosting |
| ⬜ | Session-based recommendations | Sequential models |
| ⬜ | Next purchase prediction | Classification, sequential models |
| ⬜ | Product bundle recommendations | Market basket analysis |
| ⬜ | New customer recommendations | Popularity and content-based filtering |
| ⬜ | Trending products | Time-weighted popularity |
| ⬜ | Product compatibility | Knowledge graph and business rules |

### 13.2. Intelligent search

| | Feature | Algorithm |
|---|---|---|
| ⬜ | Semantic product search | Sentence Transformers |
| ⬜ | Hybrid search | BM25 and vector similarity |
| ⬜ | Personalized search ranking | LambdaMART |
| ⬜ | Learning to rank | LightGBM, XGBoost |
| ⬜ | Query classification | NLP classification |
| ⬜ | Automatic synonym discovery | Word embeddings |
| ⬜ | Search intent detection | Transformer encoders |
| ⬜ | Visual product search | CLIP embeddings |
| ⬜ | Multilingual search | Multilingual embeddings |
| ⬜ | Voice search | Speech-to-text and NLP |
| ⬜ | Attribute extraction from queries | Named entity recognition |
| ⬜ | Query recommendations | Sequence and frequency models |

### 13.3. Dynamic pricing

| | Feature | Algorithm |
|---|---|---|
| ⬜ | Optimal price recommendation | Regression and constrained optimization |
| ⬜ | Competitor price analysis | Statistical analysis |
| ⬜ | Price elasticity estimation | Econometric models |
| ⬜ | Demand-based pricing | Gradient boosting |
| ⬜ | Inventory-based markdowns | Regression and optimization |
| ⬜ | Promotion effectiveness | Causal inference |
| ⬜ | Optimal discount prediction | Uplift modeling |
| ⬜ | Margin optimization | Constrained optimization |
| ⬜ | Price anomaly detection | Isolation Forest |
| ⬜ | Revenue forecasting | Time-series forecasting |
| ⬜ | Clearance pricing | Demand models and optimization |
| ⬜ | Promotion cannibalization | Causal and statistical models |

Pricing recommendations should respect minimum profit margins, applicable consumer protection laws and administrator-defined constraints. Initially, price changes should require human approval.

### 13.4. Demand forecasting

| | Feature | Algorithm |
|---|---|---|
| ⬜ | Daily sales prediction | LightGBM |
| ⬜ | Weekly sales prediction | Prophet, SARIMA |
| ⬜ | Monthly sales prediction | Time-series models |
| ⬜ | SKU-level forecasting | Gradient boosting |
| ⬜ | Category demand forecasting | Hierarchical forecasting |
| ⬜ | Seasonal demand prediction | SARIMA, Prophet |
| ⬜ | Stockout prediction | Classification |
| ⬜ | Overstock prediction | Regression |
| ⬜ | Supplier lead-time prediction | Regression |
| ⬜ | Automatic reorder recommendations | Forecasting and optimization |
| ⬜ | New product demand prediction | Similar-product modeling |
| ⬜ | Promotion demand forecasting | Regression |
| ⬜ | Warehouse demand prediction | Hierarchical forecasting |
| ⬜ | Demand uncertainty | Quantile regression |

### 13.5. Customer intelligence

| | Feature | Algorithm |
|---|---|---|
| ⬜ | Customer segmentation | K-Means, DBSCAN |
| ⬜ | RFM segmentation | Recency, Frequency, Monetary analysis |
| ⬜ | Customer lifetime value | BG/NBD, Gamma-Gamma |
| ⬜ | Churn prediction | XGBoost |
| ⬜ | Purchase probability | Logistic regression |
| ⬜ | Next purchase date | Survival analysis |
| ⬜ | Customer loyalty prediction | Random Forest |
| ⬜ | Discount sensitivity | Regression |
| ⬜ | Customer acquisition prediction | Classification |
| ⬜ | VIP customer identification | Clustering |
| ⬜ | Customer behavior analysis | Sequential pattern mining |
| ⬜ | Cart abandonment prediction | LightGBM |
| ⬜ | Product return probability | Classification |
| ⬜ | Customer reactivation | Uplift modeling |

### 13.6. Fraud detection

| | Feature | Algorithm |
|---|---|---|
| ⬜ | Suspicious order detection | Isolation Forest |
| ⬜ | Payment fraud detection | XGBoost |
| ⬜ | Account takeover detection | Anomaly detection |
| ⬜ | Fake account detection | Classification |
| ⬜ | Coupon abuse detection | Graph analysis |
| ⬜ | Return fraud detection | Classification |
| ⬜ | Fake review detection | NLP classification |
| ⬜ | Bot detection | Behavioral classification |
| ⬜ | Chargeback prediction | Gradient boosting |
| ⬜ | Suspicious transaction patterns | Graph neural networks |
| ⬜ | Transaction risk scoring | Ensemble models |

Fraud predictions should be used for risk assessment and manual review rather than automatically rejecting every flagged customer.

### 13.7. Product catalogue intelligence

| | Feature | Algorithm |
|---|---|---|
| ⬜ | Automatic product categorization | Text classification |
| ⬜ | Automatic attribute extraction | NLP, NER |
| ⬜ | Duplicate product detection | Embeddings and similarity |
| ⬜ | Product matching across suppliers | Entity resolution |
| ⬜ | Product image classification | Computer vision |
| ⬜ | Automatic image tagging | Vision models |
| ⬜ | Product quality scoring | Classification |
| ⬜ | Incorrect category detection | Classification |
| ⬜ | Missing attribute prediction | Classification |
| ⬜ | Product color detection | Computer vision |
| ⬜ | Counterfeit product risk | Image and metadata analysis |
| ⬜ | Catalogue anomaly detection | Isolation Forest |

### 13.8. Marketing intelligence

| | Feature | Algorithm |
|---|---|---|
| ⬜ | Email open probability | Classification |
| ⬜ | Email conversion prediction | Gradient boosting |
| ⬜ | Optimal notification time | Behavioral modeling |
| ⬜ | Campaign audience selection | Clustering |
| ⬜ | Personalized coupons | Uplift modeling |
| ⬜ | Campaign revenue prediction | Regression |
| ⬜ | Marketing budget allocation | Optimization |
| ⬜ | Customer acquisition cost prediction | Regression |
| ⬜ | Advertising attribution | Markov chains |
| ⬜ | A/B testing analysis | Bayesian statistics |
| ⬜ | Personalized landing pages | Contextual bandits |
| ⬜ | Next best action | Classification and ranking |

### 13.9. Customer service intelligence

| | Feature | Algorithm |
|---|---|---|
| ⬜ | Review sentiment analysis | NLP |
| ⬜ | Complaint classification | Text classification |
| ⬜ | Support ticket routing | Classification |
| ⬜ | Ticket priority prediction | Gradient boosting |
| ⬜ | Customer satisfaction prediction | Regression |
| ⬜ | Frequently reported problems | Topic modeling |
| ⬜ | Automatic FAQ discovery | Clustering |
| ⬜ | Support resolution time prediction | Regression |
| ⬜ | Product review summarization | Optional external LLM |
| ⬜ | Shopping assistant | Optional external LLM |
| ⬜ | Product description generation | Optional external LLM |

A local LLM is not required. Most of these features can be implemented with traditional machine learning, statistical models and pretrained encoders.

## 14. Analytics and business intelligence

| | Dashboard | KPIs |
|---|---|---|
| ⬜ | Executive | Revenue, profit, growth, gross margin |
| ⬜ | Sales | Orders, average order value, sales by channel |
| ⬜ | Products | Best sellers, profitability, product performance |
| ⬜ | Customers | Retention, churn, lifetime value |
| ⬜ | Inventory | Stock turnover, stockouts, inventory value |
| ⬜ | Marketing | ROAS, CAC, campaign conversion |
| ⬜ | Search | Search conversion, zero-result rate |
| ⬜ | Checkout | Funnel conversion, abandonment |
| ⬜ | Payments | Payment success rate, refunds, chargebacks |
| ⬜ | Logistics | Delivery time, fulfillment costs |
| ⬜ | Promotions | Discount costs, incremental revenue |
| ⬜ | Suppliers | Lead times, availability, reliability |
| ⬜ | ML performance | Accuracy, drift, prediction latency |
| ⬜ | B2B | Revenue per company, credit exposure |
| ⬜ | SaaS | MRR, ARR, tenant churn |

Additional capabilities include custom reports, scheduled reports, CSV/Excel/PDF exports, real-time dashboards, historical comparisons and configurable KPI alerts.

## 15. ML data collection

Data collection should be implemented from the first development phase. Product metadata and customer interaction events form the foundation of recommendation systems.

| | Event | Information collected |
|---|---|---|
| ⬜ | page_view | Page, session, timestamp |
| ⬜ | product_view | Product, category, session |
| ⬜ | product_impression | Product, position, placement |
| ⬜ | product_click | Product, source, position |
| ⬜ | search | Query, filters, result count |
| ⬜ | search_click | Query, product, rank |
| ⬜ | add_to_cart | Product, quantity, price |
| ⬜ | remove_from_cart | Product, quantity |
| ⬜ | add_to_wishlist | Product, customer |
| ⬜ | checkout_started | Cart value, products |
| ⬜ | purchase | Order, products, revenue |
| ⬜ | return | Product, reason |
| ⬜ | promotion_view | Campaign, placement |
| ⬜ | promotion_click | Campaign, customer |
| ⬜ | recommendation_view | Model version, products |
| ⬜ | recommendation_click | Model version, product |
| ⬜ | price_changed | Old price, new price |
| ⬜ | stock_changed | Warehouse, stock movement |
| ⬜ | payment_failed | Payment method, failure category |

Use pseudonymous identifiers where possible, enforce data retention policies and avoid collecting unnecessary personal information.

## 16. MLOps platform

| | Feature | Purpose |
|---|---|---|
| ⬜ | Data ingestion pipelines | Collect commerce events |
| ⬜ | Data validation | Detect invalid or missing data |
| ⬜ | Data preprocessing | Clean and transform datasets |
| ⬜ | Feature engineering | Generate training variables |
| ⬜ | Feature store | Reusable ML features |
| ⬜ | Dataset versioning | Reproducible training |
| ⬜ | Model training | Scheduled training pipelines |
| ⬜ | Hyperparameter tuning | Optimize model parameters |
| ⬜ | Experiment tracking | Compare experiments |
| ⬜ | Model registry | Version and approve models |
| ⬜ | Batch inference | Scheduled predictions |
| ⬜ | Real-time inference | Predictions through APIs |
| ⬜ | Model monitoring | Track model performance |
| ⬜ | Data drift detection | Detect changing input distributions |
| ⬜ | Concept drift detection | Detect changing prediction relationships |
| ⬜ | Automatic retraining | Update models when justified |
| ⬜ | Champion/challenger models | Compare production and candidate models |
| ⬜ | Model rollback | Restore previous models |
| ⬜ | Explainable AI | Explain predictions using SHAP |
| ⬜ | Human approval | Approve sensitive automated decisions |
| ⬜ | A/B testing | Measure actual business improvements |
| ⬜ | Fallback mechanisms | Continue operating when ML is unavailable |

## 17. Administration and security

| | Module | Features | In the shop today |
|---|---|---|---|
| 🟡 | Authentication | JWT, session authentication, OAuth, MFA | Tokens and two-step sign-in, which owners need; no OAuth |
| 🟡 | Authorization | RBAC, object-level permissions | Two roles: owner and customer |
| ⬜ | Audit logging | User actions and data changes | Only the time of the last change is kept |
| ⬜ | Admin dashboard | Configurable widgets |  |
| ⬜ | Approval workflows | Products, prices, refunds, promotions |  |
| ⬜ | API management | API keys, throttling, versioning |  |
| ⬜ | Webhook management | Signing, retries, delivery logs |  |
| 🟡 | GDPR | Consent, data exports, deletion requests | Data export and deleting the account; no consent |
| ⬜ | PCI DSS | Payment security controls |  |
| ⬜ | Data encryption | At rest and in transit |  |
| ⬜ | Tenant isolation | Data access enforcement |  |
| 🟡 | Rate limiting | API and storefront protection | Sign-in, new accounts, password resets, guest orders |
| ⬜ | Backup management | Automated backups and recovery |  |
| 🟡 | Observability | Logs, metrics and distributed tracing | Logs and crash dumps |
| ⬜ | Security scanning | Dependencies, containers and source code |  |
| ⬜ | Disaster recovery | Recovery procedures and testing |  |
| ⬜ | Feature flags | Controlled feature releases |  |

## 18. External integrations

| | Integration | Functionality |
|---|---|---|
| ⬜ | ERP | Products, prices, stock, orders, customers |
| ⬜ | CRM | Customer records and sales |
| ⬜ | WMS | Inventory and fulfillment |
| ⬜ | PIM | Product information |
| ⬜ | PSP | Payments and refunds |
| ⬜ | Couriers | Shipping and tracking |
| ⬜ | Accounting | Invoices and financial transactions |
| ⬜ | AADE myDATA | Greek electronic reporting requirements |
| ⬜ | Marketplaces | Products, orders and stock synchronization |
| ⬜ | Price comparison | Product feeds and competitor data |
| ⬜ | Marketing platforms | Campaigns and customer events |
| ⬜ | Supplier APIs | Catalogue, pricing and availability |
| ⬜ | SSO providers | Enterprise authentication |
| ⬜ | Tax services | International tax calculations |
