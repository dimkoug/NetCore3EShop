// Orders, customers and offers as ShopProject.Api treats them, with its refusals and texts.
type Reply = [status: number, body?: unknown];
export type Item = Record<string, unknown> & { id: number };

export const eleni = {
    id: 12, firstName: "Eleni", lastName: "Demou <b>", addressLine1: "1 Main St", addressLine2: null, zipCode: "10558", city: "Athens",
    email: "eleni@example.com", state: null, phoneNumber: null, country: "Greece", orderTotal: 641.9, orderPlaced: "2026-12-20T22:30:15.123456Z",
    expectedTotal: null, expectedAmountDue: null, status: "Received", returnReason: null as string | null, steps: ["Send", "Cancel"],
    content: {
        lines: [
            { productId: 1, title: "Aurora One", price: 350, quantity: 2, subtotal: 700 }, { productId: 11, title: "Logo Tee", price: 0, quantity: 1, subtotal: 0 },
        ],
        offers: [
            { title: "Welcome", effect: "Price", amount: 68 }, { title: "Free tee", effect: "Gift", amount: 0 }, { title: "Money back", effect: "Cashback", amount: 5 },
        ],
        deliveryCost: 9.9, delivery: "Express", payment: "BankTransfer", creditUsed: 41.9, amountDue: 600,
    },
};

/** What an offer has where a request says nothing. */
const newOffer = {
    title: "", description: "", startDate: "2026-12-23T00:00:00", endDate: "2027-01-23T00:00:00", published: false, deleted: false, type: "ItemDiscount",
    discount: "Percentage", value: 0, tiers: "", buyQuantity: 0, getQuantity: 0, oncePerOrder: false, requiredProducts: [], requiredCategories: [], requiredBrands: [],
    requiredTags: [], rewardedProducts: [], rewardedCategories: [], rewardedBrands: [], rewardedTags: [], minQuantity: 0, minSpend: 0, delivery: null,
    audience: "Everyone", group: null, idleHours: 0, activation: "Automatic", code: null, customerIds: [], pointsCost: 0, payment: null, usesPerCustomer: null,
    maxUses: null, summary: "",
};
export const offer = (id: number, more: object) => ({ ...newOffer, id, title: `Offer ${id}`, description: "Text", published: true, summary: "10% off", value: 10, ...more });

export const sales = (): Record<string, Item[]> => ({
    orders: [structuredClone(eleni), { ...structuredClone(eleni), id: 13, firstName: "Phone", lastName: "Order", email: "phone@example.com", orderTotal: 20, content: null as never }],
    customers: [
        { id: 1, email: "ada@example.com", groups: "Gold", birthday: "1990-05-01", points: 120, credit: 8.5, pointsChange: 0, creditChange: 0, orderCount: 3 },
        { id: 2, email: "bob@example.com", groups: "", birthday: null, points: 0, credit: 0, pointsChange: 0, creditChange: 0, orderCount: 0 },
    ],
    reviews: [
        { id: 1, productId: 1, productTitle: "Aurora One", name: "Eleni <b>", stars: 1, text: "It broke <i>", writtenAt: "2026-12-22T09:00:00Z", status: "Waiting" },
    ],
    offers: [
        offer(1, { title: "Tech weeks", type: "SpecialPrices", summary: "Special prices for 2 products", value: 0 }),
        offer(2, { title: "Welcome", type: "Basket", audience: "FirstOrder", activation: "CouponCode", code: "WELCOME10" }),
        offer(3, { title: "Post", type: "Basket", activation: "Voucher" }),
        offer(4, { title: "Bundle", type: "Bundle", requiredProducts: [1, 2], requiredTags: [1], audience: "CustomerGroup", group: "Gold" }),
    ],
});

const invalid = (errors: Record<string, string[]>): Reply => [400, { status: 400, errors }];
const refused = (detail: string): Reply => [400, { status: 400, detail }];
const missing = (body: any, names: string[]) => Object.fromEntries(names.filter(n => !String(body[n] ?? "").trim())
    .map(n => [n[0]!.toUpperCase() + n.slice(1), [`The ${n} field is required.`]]));

const enums: Record<string, string[]> = {
    type: ["SpecialPrices", "ItemDiscount", "BuyXGetY", "Bundle", "CrossSell", "Gift", "MixAndMatch", "Basket", "Cashback", "Delivery", "Referral"],
    discount: ["Percentage", "Amount", "FixedPrice"], delivery: ["Standard", "Express"],
    audience: ["Everyone", "FirstOrder", "ReturningCustomer", "CustomerGroup", "Birthday", "AbandonedCart"],
    activation: ["Automatic", "CouponCode", "Voucher", "AssignedCustomer", "Points", "PaymentMethod"], payment: ["BankTransfer", "CashOnDelivery"],
};
const canBeNull = ["delivery", "payment", "usesPerCustomer", "maxUses"];
const whole = ["buyQuantity", "getQuantity", "minQuantity", "idleHours", "pointsCost", "usesPerCustomer", "maxUses", "pointsChange"];
const amounts = ["value", "minSpend", "orderTotal", "creditChange"];
const dates = ["startDate", "endDate", "orderPlaced"];

/** What the API cannot even read, such as null or an empty text for a number. */
function unreadable(body: any) {
    const errors: Record<string, string[]> = {};
    const wrong = (name: string) => { errors[`$.${name}`] = [`The JSON value of ${name} could not be converted.`]; };
    for (const [name, value] of Object.entries<any>(body)) {
        if (value === null && canBeNull.includes(name)) continue;
        if (whole.includes(name) && !Number.isInteger(value)) wrong(name);
        if (amounts.includes(name) && typeof value !== "number") wrong(name);
        if (name in enums && !enums[name]!.includes(value)) wrong(name);
        if (dates.includes(name) && !/^\d{4}-\d\d-\d\dT\d\d:\d\d(:\d\d(\.\d+)?Z?)?$/.test(value ?? "")) wrong(name);
        if (name === "birthday" && value !== null && !/^\d{4}-\d\d-\d\d$/.test(value)) wrong(name);
        if (/^(required|rewarded)[A-Z]|^customerIds$/.test(name) && !Array.isArray(value)) errors[name] = [`The ${name} field is required.`];
    }
    return errors;
}

/** The rules of an offer, and nothing kept of what its choices do not use. */
function saveOffer(body: any): Reply | Omit<Item, "id"> {
    const o = { ...newOffer, ...body };
    const uses = (...types: string[]) => types.includes(o.type);
    const drop = (kept: boolean, names: string[]) => { if (!kept) for (const n of names) o[n] = newOffer[n as keyof typeof newOffer]; };
    drop(uses("Bundle", "CrossSell", "Gift"), ["requiredProducts", "requiredCategories", "requiredBrands", "requiredTags"]);
    drop(uses("ItemDiscount", "BuyXGetY", "CrossSell", "Gift", "MixAndMatch"), ["rewardedProducts", "rewardedCategories", "rewardedBrands", "rewardedTags"]);
    drop(uses("ItemDiscount", "Basket"), ["tiers"]);
    drop(uses("BuyXGetY", "MixAndMatch"), ["buyQuantity"]);
    drop(uses("BuyXGetY"), ["getQuantity"]);
    drop(uses("Delivery"), ["delivery"]);
    drop(o.audience === "CustomerGroup", ["group"]);
    drop(o.audience === "AbandonedCart", ["idleHours"]);
    drop(o.activation === "CouponCode", ["code"]);
    drop(o.activation === "AssignedCustomer", ["customerIds"]);
    drop(o.activation === "Points", ["pointsCost"]);
    drop(o.activation === "PaymentMethod", ["payment"]);
    o.tiers ??= "";
    if (o.type === "MixAndMatch") o.discount = "FixedPrice";
    if (o.type === "BuyXGetY") o.discount = "Percentage";
    if (o.type === "Referral") o.discount = "Amount";

    const parts = o.requiredProducts.length + o.requiredCategories.length + o.requiredBrands.length + o.requiredTags.length;
    if (o.endDate < o.startDate) return refused("An offer cannot end before it starts.");
    if (!uses("SpecialPrices", "Gift") && !o.tiers && o.discount !== "FixedPrice" && !(o.value > 0 && (o.discount !== "Percentage" || o.value <= 100)))
        return refused(o.discount === "Percentage" ? "The percentage has to be between 0 and 100." : "The amount is missing.");
    if (o.type === "BuyXGetY" && o.getQuantity < 1) return refused("Enter how many products get the discount.");
    if (o.type === "Bundle" && parts < 2) return refused("A bundle needs at least two parts.");
    if (o.type === "CrossSell" && parts < 1) return refused("Select what has to be bought.");
    if (o.type === "Gift" && !o.rewardedProducts.length) return refused("Select the gift.");
    if (uses("Basket", "Cashback") && o.discount === "FixedPrice") return refused("Choose a percentage or an amount.");
    if (o.activation === "AssignedCustomer" && !o.customerIds.length) return refused("Select the customers.");
    if (o.activation === "Points" && o.pointsCost < 1) return refused("Enter how many points the offer costs.");
    if (o.activation === "PaymentMethod" && !o.payment) return refused("Select the payment method.");
    if (o.audience === "CustomerGroup" && !o.group?.trim()) return refused("Enter the customer group.");
    if (o.audience === "AbandonedCart" && o.idleHours < 1) return refused("Enter after how many hours a cart is abandoned.");
    if (o.activation === "CouponCode" && !o.code?.trim()) return refused("Coupon code is required.");
    return { ...o, code: o.code?.trim().toUpperCase() ?? null };
}

const templates = [
    { title: "Products", templates: [
        {
            title: "Flash sale", example: "30% off for 24 hours", toDo: "Choose the products, categories, brands or tags that get the discount.",
            values: {
                title: "Flash sale", description: "30% off for 24 hours", published: "true", type: "ItemDiscount", value: "30", startDate: "2026-12-23T14:05",
                endDate: "2026-12-24T14:05",
            },
        },
    ] },
    { title: "Quantity", templates: [
        {
            title: "Tiered quantity discount", example: "3 items: 5%, 5 items: 10%", toDo: null,
            values: { title: "Tiered quantity discount", description: "3 items: 5%, 5 items: 10%", published: "true", type: "ItemDiscount", tiers: "3:5,5:10" },
        },
        {
            title: "Cheapest item discount", example: "50% off the cheapest product", toDo: null,
            values: {
                title: "Cheapest item discount", description: "50% off the cheapest product", published: "true", type: "BuyXGetY", value: "50", buyQuantity: "0",
                getQuantity: "1", oncePerOrder: "true",
            },
        },
    ] },
];

/** Answers for the three sections of sales, or not at all where every section does the same. */
export function salesAnswer(stored: Record<string, Item[]>, vouchers: { code: string; usedAt: string | null }[],
    method: string, [section = "", id, part, more]: string[], url: URL, body: any): Reply | undefined {
    const items = stored[section]!, item = items.find(i => i.id === Number(id));
    if (["customers", "reviews"].includes(section) && (method === "POST" || method === "DELETE")) return [405];
    if (section === "offers" && id === "templates" && method === "GET") return [200, templates];
    if (section === "offers" && part === "vouchers") {
        if (!item) return [404, { status: 404 }];
        if (method === "GET") return [200, vouchers];
        if (item.activation !== "Voucher") return refused("This offer is not activated with vouchers.");
        if (more === "email") return [200, { sent: body.group === "Gold" ? 1 : 3 }];
        if (!Number.isInteger(body.count)) return invalid({ "$.count": ["The JSON value could not be converted."] });
        if (body.count < 1 || body.count > 500) return refused("Enter a number from 1 to 500.");
        for (let i = 0; i < body.count; i++) vouchers.push({ code: `NEW${vouchers.length + 1}`, usedAt: null });
        return [204];
    }
    if (section === "orders" && part === "steps") {
        if (!item) return [404, { status: 404 }];
        if (!(item.steps as string[]).includes(body.step)) return refused("This is no longer possible. Look at the order again.");
        const next: Record<string, [string, string[]]> = {
            Send: ["Sent", ["Deliver"]], Deliver: ["Delivered", []], Cancel: ["Cancelled", []], AcceptReturn: ["Returned", []], RefuseReturn: ["Delivered", []],
        };
        [item.status, item.steps] = next[body.step]!;
        return [204];
    }
    const by = { orders: ["id", "firstName", "lastName", "email"], customers: ["email"], reviews: ["productTitle"] }[section];
    if (by && method === "GET" && (id === undefined || id === "options")) {
        const q = url.searchParams.get("q")?.toLowerCase() ?? "", ids = url.searchParams.getAll("ids").map(Number);
        const found = ids.length ? items.filter(i => ids.includes(i.id)) : items.filter(i => by.some(name => String(i[name]).toLowerCase().includes(q)));
        if (id === "options") return section === "customers" ? [200, found.slice(0, 20).map(i => ({ id: i.id, title: i.email }))] : [404];
        return [200, { items: found, totalCount: found.length, page: 1, totalPages: 1 }];
    }
    if (method !== "POST" && method !== "PUT") return undefined;

    if (method === "PUT" && !item) return [404, { status: 404 }];
    if (section === "reviews") {
        if (["stars", "name", "text"].some(name => body[name] !== item![name])) return refused("The customer has changed this review. Load the page again and look at it.");
        item!.status = body.status;
        return [204];
    }
    const required = { orders: ["firstName", "lastName", "addressLine1", "zipCode", "city", "email", "country"], offers: ["title", "description"] }[section] ?? [];
    const errors = { ...unreadable(body), ...missing(body, required) };
    if (Object.keys(errors).length) return invalid(errors);

    let next: Omit<Item, "id">;
    if (section === "orders") {
        const total = body.orderTotal ?? 0;
        if (item?.content && total !== item.orderTotal) return refused("The total of an order with products follows from its lines and cannot be changed.");
        next = { ...eleni, ...body, orderTotal: total, content: item?.content ?? null };
    } else if (section === "customers") {
        const points = Number(item!.points) + (body.pointsChange ?? 0), credit = Number(item!.credit) + (body.creditChange ?? 0);
        if (points < 0) return refused("Points cannot be negative.");
        if (credit < 0) return refused("Credit cannot be negative.");
        next = { ...item, groups: body.groups ?? "", birthday: body.birthday ?? null, points, credit };
    } else {
        const saved = saveOffer(body);
        if (Array.isArray(saved)) return saved;
        next = saved;
    }
    if (item) {
        Object.assign(item, next, { id: item.id });
        return [204];
    }
    const added = { ...next, id: Math.max(...items.map(i => i.id)) + 1 };
    items.push(added);
    return [201, { id: added.id }];
}
