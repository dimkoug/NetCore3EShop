// What can be managed: the menu, lists and forms are all made from these descriptions.
import { money, type OrderStatus } from "../api";
import { deliveries, payments } from "../components/CartOptions";
import { orderStatuses } from "../components/OrderContent";
import type { Choice, Field, Values } from "./fields";

export interface Section {
    /** Part of the address, here and in the API. */
    path: string;
    title: string;
    singular: string;
    group: "Sales" | "Catalogue" | "Content";
    /** The first one names the item and leads to its form. `kind` is for what the form does not have, `text` for what is put together. */
    columns: { name: string; label: string; kind?: Field["kind"]; text?: (item: Values) => string }[];
    fields: Field[];
    /** Values of something new, where they are not empty. */
    defaults?: Values | (() => Values);
    /** False where the API only lets owners read and change: nothing can be added or deleted. */
    canAdd?: boolean;
    /** What the search looks at, for lists that have one. */
    search?: string;
}

const title: Field = { name: "title", label: "Title", kind: "text", required: true };
const description: Field = { name: "description", label: "Description", kind: "textarea", required: true };
const tags: Field = { name: "selectedTags", label: "Tags", kind: "select", options: "tags", multiple: true };
const newPictures: Field = { name: "newMedia", label: "Pictures", kind: "pictures", help: "They are added to the pictures that are already there." };
const visibility: Field[] = [
    { name: "published", label: "Published", kind: "checkbox", help: "The public can see it." },
    { name: "deleted", label: "Deleted", kind: "checkbox", help: "Hidden, but kept. You can bring it back." },
];
const titleColumn = { name: "title", label: "Title" };

const order: Field = { name: "order", label: "Order", kind: "number", required: true, help: "Lower numbers come first." };

const choices = (texts: Record<string, string>): Choice[] => Object.entries(texts).map(([value, label]) => ({ value, label }));

// The names and texts of an offer are those of OfferModel and OfferText in the application layer.
const activations: Record<string, string> = {
    Automatic: "Automatically", CouponCode: "With a coupon code", Voucher: "With a single-use voucher", AssignedCustomer: "For selected customers",
    Points: "By paying with points", PaymentMethod: "By choosing a payment method",
};
const when = (name: string, ...values: string[]) => (item: Values) => values.includes(String(item[name]));
const hasSteps = when("type", "ItemDiscount", "Basket");
const inPart = (part: Field["part"], ...fields: Field[]) => fields.map((field): Field => ({ ...field, part }));
const scope = (prefix: "required" | "rewarded", showWhen: Field["showWhen"]): Field[] => [
    { name: `${prefix}Products`, label: "Products", kind: "picker", source: "products", multiple: true, showWhen },
    { name: `${prefix}Categories`, label: "Categories", kind: "select", options: "shop-categories", multiple: true, showWhen },
    { name: `${prefix}Brands`, label: "Brands", kind: "select", options: "brands", multiple: true, showWhen },
    { name: `${prefix}Tags`, label: "Tags", kind: "select", options: "tags", multiple: true, showWhen },
];

const offerFields: Field[] = [
    title, description,
    { name: "startDate", label: "Starts at", kind: "datetime", required: true }, { name: "endDate", label: "Ends at", kind: "datetime", required: true },
    ...inPart({ title: "What it gives" },
        {
            name: "type", label: "Type", kind: "select", required: true,
            options: [
                ...choices({
                    ItemDiscount: "Discount on products", BuyXGetY: "Buy some, get some free or cheaper", Bundle: "Bundle: a discount when bought together",
                    CrossSell: "Buy one thing, get others cheaper", Gift: "Free gift", MixAndMatch: "Mix and match: any few for one price",
                    Basket: "Discount on the whole cart", Cashback: "Cashback: credit for a later order", Delivery: "Cheaper or free delivery",
                    Referral: "Reward for bringing in a new customer",
                }),
                // The prices themselves have no form yet.
                { value: "SpecialPrices", label: "Special price per product", kept: true },
            ],
        },
        {
            name: "discount", label: "Discount", kind: "select", required: true, options: choices({ Percentage: "Percentage off", Amount: "Amount off", FixedPrice: "New price" }),
            showWhen: when("type", "ItemDiscount", "Bundle", "CrossSell", "Basket", "Cashback", "Delivery"),
        },
        {
            name: "value", label: "Percentage or amount", kind: "money", empty: 0, help: "100 percent means free.",
            showWhen: when("type", "ItemDiscount", "BuyXGetY", "Bundle", "CrossSell", "MixAndMatch", "Basket", "Cashback", "Delivery", "Referral"),
            requiredWhen: item => !(hasSteps(item) && item.tiers),
        },
        {
            name: "tiers", label: "Steps", kind: "text", showWhen: hasSteps,
            help: "Instead of one percentage or amount: from which number of products, or from which spend for the whole cart. Example: 3: 5, 5: 10",
        },
        { name: "buyQuantity", label: "Products to buy", kind: "number", required: true, showWhen: when("type", "BuyXGetY", "MixAndMatch") },
        { name: "getQuantity", label: "Products that get the discount", kind: "number", required: true, showWhen: when("type", "BuyXGetY") },
        {
            name: "oncePerOrder", label: "Only once per order", kind: "checkbox", showWhen: when("type", "BuyXGetY", "Bundle", "CrossSell", "Gift", "MixAndMatch"),
        },
        { name: "delivery", label: "Way of delivery", kind: "select", none: "Any", options: choices(deliveries), showWhen: when("type", "Delivery") }),
    ...inPart({ title: "What has to be bought", help: "For a bundle, one product of every entry is needed. Otherwise any one of them is enough." },
        ...scope("required", when("type", "Bundle", "CrossSell", "Gift"))),
    ...inPart({ title: "What gets the discount, or the gift", help: "Leave everything open for all products. A gift has to be a product." },
        ...scope("rewarded", when("type", "ItemDiscount", "BuyXGetY", "CrossSell", "Gift", "MixAndMatch"))),
    ...inPart({ title: "Conditions" },
        { name: "minQuantity", label: "Minimum number of products", kind: "number", empty: 0 },
        { name: "minSpend", label: "Minimum spend", kind: "money", empty: 0 },
        {
            name: "audience", label: "For", kind: "select", required: true,
            options: choices({
                Everyone: "Everyone", FirstOrder: "Customers without an order", ReturningCustomer: "Customers who ordered before", CustomerGroup: "A customer group",
                Birthday: "Customers in the week of their birthday", AbandonedCart: "Visitors who come back to an abandoned cart",
            }),
        },
        {
            name: "group", label: "Customer group", kind: "text", required: true, showWhen: when("audience", "CustomerGroup"),
            help: "The name of the group, as you gave it to customers under Customers.",
        },
        { name: "idleHours", label: "Hours without a change", kind: "number", required: true, showWhen: when("audience", "AbandonedCart") }),
    ...inPart({ title: "Activation" },
        { name: "activation", label: "Activated", kind: "select", required: true, options: choices(activations) },
        { name: "code", label: "Coupon code", kind: "text", required: true, showWhen: when("activation", "CouponCode") },
        {
            name: "customerIds", label: "Customers", kind: "picker", source: "customers", multiple: true, showWhen: when("activation", "AssignedCustomer"),
        },
        { name: "pointsCost", label: "Points it costs", kind: "number", required: true, showWhen: when("activation", "Points") },
        { name: "payment", label: "Payment method", kind: "select", required: true, options: choices(payments), showWhen: when("activation", "PaymentMethod") },
        { name: "usesPerCustomer", label: "Uses per customer", kind: "number", help: "Leave empty for no limit." },
        { name: "maxUses", label: "Uses in total", kind: "number", help: "Leave empty for no limit." }),
    ...visibility,
];

/** Midnight of a day, as the inputs write it. */
const midnight = (year: number, month: number, day: number) => new Date(Date.UTC(year, month, day)).toISOString().slice(0, 19);

export const sections: Section[] = [
    {
        path: "orders", title: "Orders", singular: "order", group: "Sales", search: "name, email or number",
        columns: [
            { name: "id", label: "Order", text: item => `Order ${item.id}` }, { name: "orderPlaced", label: "Placed at (UTC)" },
            { name: "lastName", label: "Customer", text: item => `${item.firstName} ${item.lastName}` }, { name: "orderTotal", label: "Total" },
            { name: "status", label: "Status", text: item => orderStatuses[item.status as OrderStatus] },
        ],
        fields: [
            { name: "firstName", label: "First name", kind: "text", required: true }, { name: "lastName", label: "Last name", kind: "text", required: true },
            { name: "addressLine1", label: "Address", kind: "text", required: true }, { name: "addressLine2", label: "Address line 2", kind: "text" },
            { name: "zipCode", label: "Zip code", kind: "text", required: true }, { name: "city", label: "City", kind: "text", required: true },
            { name: "state", label: "State", kind: "text" }, { name: "country", label: "Country", kind: "text", required: true },
            { name: "email", label: "Email", kind: "text", required: true }, { name: "phoneNumber", label: "Phone number", kind: "text" },
            {
                name: "orderTotal", label: "Total", kind: "money", required: true,
                help: "If the order has products, the total follows from them and cannot be changed.",
            },
            { name: "orderPlaced", label: "Placed at (UTC)", kind: "datetime", required: true },
        ],
        defaults: () => ({ orderPlaced: new Date().toISOString().slice(0, 19) }),
    },
    {
        path: "reviews", title: "Reviews", singular: "review", group: "Sales", search: "product", canAdd: false,
        columns: [
            { name: "productTitle", label: "Product" }, { name: "stars", label: "Stars", kind: "number" }, { name: "name", label: "Customer" },
            { name: "writtenAt", label: "Written at (UTC)", kind: "datetime" }, { name: "status", label: "Decision" },
        ],
        fields: [{
            name: "status", label: "Decision", kind: "select", required: true, help: "The public only sees approved reviews.",
            options: choices({ Waiting: "Waiting", Approved: "Approved", Refused: "Refused" }),
        }],
    },
    {
        path: "customers", title: "Customers", singular: "customer", group: "Sales", search: "email", canAdd: false,
        columns: [
            { name: "email", label: "Email" }, { name: "groups", label: "Groups" }, { name: "orderCount", label: "Orders", kind: "number" },
            { name: "points", label: "Points", kind: "number" }, { name: "credit", label: "Credit", kind: "money" },
        ],
        fields: [
            {
                name: "groups", label: "Groups, separated by commas", kind: "text", help: "For example B2B. Offers can be limited to a group. Loyalty levels come on top by themselves.",
            },
            { name: "birthday", label: "Birthday", kind: "date" },
            { name: "pointsChange", label: "Add points (or take them with a minus)", kind: "number", empty: 0 },
            { name: "creditChange", label: "Add credit (or take it with a minus)", kind: "money", empty: 0, negative: true },
        ],
    },
    {
        path: "loyalty-levels", title: "Loyalty levels", singular: "loyalty level", group: "Sales",
        columns: [titleColumn, { name: "minSpend", label: "Spent within a year" }],
        fields: [
            { ...title, help: "Customers who reach it belong to the group of this name. Offers can be limited to it." },
            {
                name: "minSpend", label: "Spent within a year", kind: "money", required: true,
                help: "In euros, for products of the last 12 months without delivery. Only the highest level that somebody reaches counts.",
            },
        ],
    },
    {
        path: "offers", title: "Offers", singular: "offer", group: "Sales",
        columns: [
            titleColumn, { name: "summary", label: "Offer" },
            { name: "activation", label: "Activated", text: item => `${activations[String(item.activation)]}${item.code ? `: ${item.code}` : ""}` },
            { name: "startDate", label: "Starts at" }, { name: "endDate", label: "Ends at" },
        ],
        fields: offerFields,
        // Dates are meant in the time zone of the shop, so they are only ever handled as they are written.
        defaults: () => {
            const today = new Date(), day = [today.getMonth(), today.getDate()] as const;
            return {
                type: "ItemDiscount", discount: "Percentage", audience: "Everyone", activation: "Automatic",
                startDate: midnight(today.getFullYear(), ...day), endDate: midnight(today.getFullYear(), day[0] + 1, day[1]),
            };
        },
    },
    {
        path: "products", title: "Products", singular: "product", group: "Catalogue", search: "title",
        columns: [titleColumn, { name: "brandTitle", label: "Brand" }, { name: "price", label: "Price" },
            { name: "stock", label: "Stock", text: item => item.stock === 0 ? "Sold out" : String(item.stock ?? "Not counted") }, { name: "parentTitle", label: "Goes well with" }],
        fields: [
            title, { name: "brandId", label: "Brand", kind: "select", options: "brands", required: true },
            { name: "price", label: "Price in euros", kind: "money", required: true }, order, { ...description, required: false },
            {
                name: "selectedCategories", label: "Categories", kind: "select", options: "shop-categories", multiple: true, lowest: true,
                help: "At least one. Only categories without others below them can have products.",
            },
            tags,
            {
                name: "parentId", label: "Goes well with", kind: "picker", source: "products",
                help: "This product is then shown on the page of the chosen one.",
            },
            {
                name: "variantOfId", label: "Variant of", kind: "picker", source: "products",
                help: "For the same product in another colour or size. Lists only show the chosen one, and its page offers the choice.",
            },
            { name: "hero", label: "Main picture", kind: "picture" }, { ...newPictures, label: "More pictures" }, ...visibility,
            { name: "featured", label: "Featured", kind: "checkbox", help: "Shown on the front page." },
        ],
        defaults: { order: 0 },
    },
    {
        path: "shop-categories", title: "Shop categories", singular: "shop category", group: "Catalogue", columns: [titleColumn],
        fields: [
            title, { name: "parentId", label: "Parent", kind: "select", options: "shop-categories" },
            { ...order, help: "Lower numbers come first among the categories with the same parent." },
            { name: "hero", label: "Picture", kind: "picture", help: "Shown on the front page." }, ...visibility,
        ],
        defaults: { order: 0 },
    },
    { path: "brands", title: "Brands", singular: "brand", group: "Catalogue", columns: [titleColumn], fields: [title, ...visibility] },
    {
        path: "features", title: "Product features", singular: "product feature", group: "Catalogue", columns: [titleColumn],
        fields: [
            title,
            {
                name: "selectedCategories", label: "Categories", kind: "select", options: "shop-categories", multiple: true,
                help: "At least one. Customers can filter by the feature there.",
            },
            ...visibility,
        ],
    },
    {
        path: "feature-attributes", title: "Feature values", singular: "feature value", group: "Catalogue",
        columns: [titleColumn, { name: "featureTitle", label: "Feature" }],
        fields: [title, { name: "featureId", label: "Feature", kind: "select", options: "features", required: true }, ...visibility],
    },
    { path: "tags", title: "Tags", singular: "tag", group: "Catalogue", columns: [titleColumn], fields: [title, ...visibility] },
    {
        path: "blog-posts", title: "Blog posts", singular: "blog post", group: "Content", columns: [titleColumn],
        fields: [
            title, description, { name: "selectedCategories", label: "Categories", kind: "select", options: "blog-categories", multiple: true }, tags,
            newPictures, ...visibility,
        ],
    },
    {
        path: "blog-categories", title: "Blog categories", singular: "blog category", group: "Content",
        columns: [titleColumn, { name: "parentTitle", label: "Parent" }, { name: "hero", label: "Picture" }],
        fields: [
            title, { name: "parentId", label: "Parent", kind: "select", options: "blog-categories" }, { name: "hero", label: "Picture", kind: "picture" },
            ...visibility,
        ],
    },
    {
        path: "events", title: "Events", singular: "event", group: "Content",
        columns: [
            titleColumn, { name: "startDate", label: "Starts at" }, { name: "endDate", label: "Ends at" }, { name: "eventLocationTitle", label: "Location" },
        ],
        fields: [
            title, { name: "eventLocationId", label: "Location", kind: "select", options: "event-locations", required: true }, description,
            { name: "startDate", label: "Starts at", kind: "datetime", required: true }, { name: "endDate", label: "Ends at", kind: "datetime", required: true },
            tags, newPictures, ...visibility,
        ],
    },
    { path: "event-locations", title: "Event locations", singular: "event location", group: "Content", columns: [titleColumn], fields: [title, ...visibility] },
    {
        path: "appointments", title: "Appointments", singular: "appointment", group: "Content",
        columns: [titleColumn, { name: "startDate", label: "Starts at" }],
        fields: [title, { name: "startDate", label: "Starts at", kind: "datetime", required: true }, description, ...visibility],
    },
    {
        path: "press-releases", title: "Press releases", singular: "press release", group: "Content", columns: [titleColumn],
        fields: [title, description, { name: "mediaPath", label: "Picture", kind: "picture" }, ...visibility],
    },
    {
        path: "banners", title: "Banners", singular: "banner", group: "Content",
        columns: [{ name: "location", label: "Place" }, { name: "url", label: "Link" }, { name: "imagePath", label: "Picture" }],
        fields: [
            {
                name: "location", label: "Place", kind: "select", required: true,
                options: [{ value: "TOP", label: "Top" }, { value: "BOTTOM", label: "Bottom" }, { value: "LEFT", label: "Left" }, { value: "RIGHT", label: "Right" }],
            },
            { name: "url", label: "Link", kind: "text", help: "The page that a click opens, for example /products." },
            { name: "code", label: "Text", kind: "textarea", help: "Shown if there is no picture." },
            { name: "imagePath", label: "Picture", kind: "picture" }, ...visibility,
        ],
        defaults: { location: "TOP" },
    },
    {
        path: "media", title: "Media", singular: "media file", group: "Content", columns: [{ name: "mediaPath", label: "Picture" }],
        fields: [{ name: "mediaPath", label: "Picture", kind: "picture", required: true }, ...visibility],
    },
];

/** The groups of the menu that have something in them, in its order. */
export const groups = (["Sales", "Catalogue", "Content"] as const)
    .map(name => ({ name, sections: sections.filter(s => s.group === name) }))
    .filter(g => g.sections.length > 0);

const dateAndTime = new Intl.DateTimeFormat("en-IE", { dateStyle: "medium", timeStyle: "short", timeZone: "UTC" });
/** A time as the API wrote it, not moved to the time zone of the browser. Its label says which one is meant. */
export const timeText = (time: string) => dateAndTime.format(new Date(time.replace(/Z?$/, "Z")));

/** How a value of an item is shown. */
export const kindOf = (section: Section, name: string) =>
    section.columns.find(c => c.name === name)?.kind ?? section.fields.find(f => f.name === name)?.kind;

/** A value of an item as text for people. */
export function textOf(section: Section, name: string, item: Values) {
    const field = section.fields.find(f => f.name === name), value = item[name], kind = kindOf(section, name);
    const text = section.columns.find(c => c.name === name)?.text;
    if (text) return text(item);
    if (value === null || value === undefined || value === "") return "";
    if (kind === "money") return money(Number(value));
    if (kind === "datetime") return timeText(String(value));
    if (field?.kind === "select" && typeof field.options !== "string") return field.options.find(o => o.value === value)?.label ?? String(value);
    return String(value);
}

export const nameOf = (section: Section, item: Values) => textOf(section, section.columns[0]!.name, item) || "No title";
