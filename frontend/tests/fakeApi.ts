import { vi } from "vitest";

const products = [
    { id: 1, title: "Aurora One", brand: "Aurora", price: 699, offerPrice: null as number | null, picture: "/images/demo/aurora-one.svg" },
    { id: 11, title: "Pelagos Logo Tee", brand: "Pelagos", price: 19.99, offerPrice: null as number | null, picture: "/images/demo/tee.svg" },
];

const categories = [{ id: 1, title: "Clothing", parent: null }, { id: 2, title: "Shoes", parent: 1 }];
const features = [{ title: "Colour", values: ["Black", "Red"], category: 2 }];

const posts = [
    { id: 3, title: "Greek coffee in five minutes", excerpt: "Cold water, fine grind…", picture: "/uploaded_files/briki.png", date: "2026-12-20" },
    { id: 2, title: "How to choose a laptop", excerpt: "Weight, battery and memory.", picture: null, date: "2026-12-01" },
];
const events = [
    { id: 4, title: "Coffee tasting", excerpt: "Three origins.", picture: null, start: "2027-01-05T18:00:00", end: "2027-01-05T20:00:00", location: "Athens store", over: false },
    { id: 5, title: "Winter fair", excerpt: "It was fun.", picture: null, start: "2026-11-30T10:00:00", end: "2026-12-02T18:00:00", location: null, over: true },
];
const releases = [{ id: 6, title: "Athens store opens on Sundays", excerpt: "Longer hours.", picture: null, date: "2026-12-10" }];

type Reply = [status: number, body?: unknown];

/** The orders of ada@example.com: 41 can still be cancelled, 40 can be returned, 30 is long ago. */
const myOrders = () => [
    { id: 41, placedAt: "2026-12-22T09:00:00Z", total: 703.9, status: "Received", deliveredAt: null, canCancel: true, canReturn: false },
    { id: 40, placedAt: "2026-12-10T09:00:00Z", total: 703.9, status: "Delivered", deliveredAt: "2026-12-14T09:00:00Z", canCancel: false, canReturn: true },
    { id: 30, placedAt: "2026-05-10T09:00:00Z", total: 703.9, status: "Delivered", deliveredAt: "2026-05-12T09:00:00Z", canCancel: false, canReturn: false },
].map(order => ({
    ...order,
    address: { firstName: "Ada", lastName: "Lovelace <b>", addressLine1: "1 Main St", addressLine2: null, zipCode: "10558", city: "Athens", state: null, country: "Greece", email: "ada@example.com", phoneNumber: null },
    content: {
        lines: [{ productId: 1, title: "Aurora One", price: 699, quantity: 1, subtotal: 699 }], offers: [],
        deliveryCost: 4.9, delivery: "Standard", payment: "BankTransfer", creditUsed: 0, amountDue: 703.9,
    },
}));

/**
 * Behaves like ShopProject.Api as far as the front end can tell. `overrides` replaces single answers, `saved` are the ids
 * of products that are already in the customer's saved cart.
 */
export function fakeApi(overrides: Record<string, () => Reply> = {}, saved: number[] = []) {
    const requests: { call: string; body: any; token: string | null }[] = [];
    const quantities = new Map<number, number>();
    let cartId = "cart-1";
    let codes: string[] = [];
    let redeemed = false;
    let choices = { delivery: "Standard", payment: "BankTransfer", useCredit: false };

    // Standard delivery is free, next day costs 5. SAVE10 takes 10% off, 100 points take off 5. The customer has 8 credit.
    const cart = (token: string | null) => {
        const lines = [...quantities].map(([id, quantity]) => {
            const { title, price } = products.find(p => p.id === id)!;
            return { productId: id, title, price, quantity, subtotal: price * quantity };
        });
        const subtotal = lines.reduce((sum, l) => sum + l.subtotal, 0);
        const offers = [];
        if (codes.includes("SAVE10")) offers.push({ title: "Welcome", effect: "Price", amount: Math.round(subtotal * 10) / 100 });
        if (redeemed && token) offers.push({ title: "Points for euros", effect: "Price", amount: 5 });
        const delivery = choices.delivery === "Express" ? 5 : 0;
        const total = subtotal + delivery - offers.reduce((sum, o) => sum + o.amount, 0);
        const creditUsed = choices.useCredit && token ? Math.min(8, total) : 0;
        return {
            id: cartId, lines, subtotal, offers, delivery, total, creditUsed, amountDue: total - creditUsed,
            pictures: Object.fromEntries(lines.map(l => [l.productId, products.find(p => p.id === l.productId)!.picture])),
            gifts: quantities.has(1) ? [{ productId: 11, title: "Pelagos Logo Tee" }] : [],
            codes: codes.map(code => ({ code, applied: code === "SAVE10" })), cashback: 0,
            deliveryMethod: choices.delivery, payment: choices.payment, useCredit: choices.useCredit,
            deliveryOptions: [{ method: "Standard", cost: 0 }, { method: "Express", cost: 5 }],
            pointsOffers: token ? [{ offerId: 7, title: "Points for euros", points: 100, chosen: redeemed, affordable: true }] : [],
            points: token ? 120 : null, credit: token ? 8 : null,
        };
    };
    let birthday: string | null = null, wantsNews = false;
    const orders = myOrders();
    const account = () => ({ points: 120, credit: 8, referralCode: "FRIEND22", birthday, wantsNews, groups: ["Gold"], email: "ada@example.com", roles: ["Client"] });

    // The way into the account. Its password is Passw0rd!, the code of the authenticator app 123456.
    let password = "Passw0rd!", twoFactor = false, issued = 0;
    const tokens = () => ({ accessToken: `renewed-${++issued}`, refreshToken: `renewed-refresh-${issued}`, expiresIn: 3600 });
    const recoveryCodes = ["AAAA-1111", "BBBB-2222"];
    function security(call: string, body: any): Reply {
        const refused = (detail: string): Reply => [400, { status: 400, detail }];
        if (call === "GET ") return [200, { twoFactor, recoveryCodesLeft: twoFactor ? 2 : 0, emailConfirmed: true, twoFactorRequired: false }];
        if (call === "POST /email/confirmation") return [204];
        if (call === "GET /personal-data") return [200, { Email: "ada@example.com" }];
        if (call === "POST /two-factor" && body.code !== "123456") return refused("This code is not right.");
        if ((body.currentPassword ?? body.password) !== password) return refused("Incorrect password.");
        switch (call) {
            case "PUT /password":
                if (body.newPassword.length < 10) return [400, { status: 400, errors: { NewPassword: ["The password is too short."] } }];
                password = body.newPassword;
                return [200, tokens()];
            case "POST /email": return body.newEmail === "ada@example.com" ? refused("This is already your email address.") : [204];
            case "POST /authenticator": return twoFactor ? refused("Two-step sign-in is already on.")
                : [200, { sharedKey: "abcd efgh", uri: "otpauth://totp/Shop:ada?secret=ABCDEFGH&issuer=Shop&digits=6" }];
            case "POST /two-factor": twoFactor = true; return [200, { recoveryCodes, ...tokens() }];
            case "DELETE /two-factor": twoFactor = false; return [200, tokens()];
            case "POST /recovery-codes": return [200, { recoveryCodes: ["CCCC-3333"] }];
            case "DELETE ": return [204];
            default: return [404, { status: 404 }];
        }
    }

    function answer(method: string, url: URL, body: any, token: string | null): Reply {
        const asked = url.pathname.replace("/api", "");
        const override = overrides[`${method} ${asked}`];
        if (override) return override();
        if (cartId !== "cart-1" && asked.startsWith("/carts/cart-1")) return [200, { ...cart(token), id: "cart-1", lines: [] }];
        const path = asked.replace(`/carts/${cartId}`, "/carts/cart-1");

        if (path === "/products") {
            const q = url.searchParams.get("q")?.toLowerCase() ?? "";
            const items = products.filter(p => p.title.toLowerCase().includes(q));
            return [200, { items, totalCount: q ? items.length : 30, page: Number(url.searchParams.get("page") ?? 1), totalPages: q ? 1 : 3 }];
        }
        if (path === "/products/1")
            return [200, {
                ...products[0], description: "A phone.", pictures: [products[0]!.picture],
                features: [{ name: "Colour", value: "Black" }], related: [products[1]], categoryId: 2,
                deliveryOptions: [{ method: "Standard", cost: 0 }, { method: "Express", cost: 5 }],
            }];
        if (path === "/home")
            return [200, {
                departments: [{ id: 1, title: "Clothing", categories: [{ id: 2, title: "Shoes", picture: "/images/demo/shoe.svg" }] }],
                offers: [], featured: products,
            }];
        // Lists have the beginning of a text, the page of one item has all of it and all pictures.
        const list = (items: unknown[]): Reply => [200, { items, totalCount: items.length, page: Number(url.searchParams.get("page") ?? 1), pageSize: 12, totalPages: 1 }];
        const details = ({ excerpt, picture, ...rest }: { excerpt: string; picture: string | null }): Reply =>
            [200, { ...rest, text: `All of it.\n${excerpt}`, pictures: picture ? [picture] : [] }];
        if (path === "/blog/categories") return [200, [{ id: 1, title: "Guides" }, { id: 2, title: "Coffee guides" }]];
        if (path === "/blog") {
            const asked = url.searchParams.get("categoryId");
            if (asked && !["1", "2"].includes(asked)) return [404, { status: 404 }];
            return list(asked === "2" ? posts.slice(0, 1) : posts);
        }
        if (path === "/events") return list(events);
        if (path === "/press-releases") return list(releases);
        const [, kind, id] = path.split("/");
        const found = ({ blog: posts, events, "press-releases": releases } as Record<string, { id: number; excerpt: string; picture: string | null }[]>)[kind!]
            ?.find(item => String(item.id) === id);
        if (found) return details(found);
        if (path === "/offers") return [200, [{ id: 1, title: "Tech weeks", description: "Lower prices on electronics.", end: "2027-01-13T00:00:00" }]];
        if (path === "/banners") return [200, []];
        if (path === "/categories") {
            const below = (parent: number | null): unknown[] =>
                categories.filter(c => c.parent === parent).map(({ id, title }) => ({ id, title, children: below(id) }));
            return [200, below(null)];
        }
        if (path === "/brands") return [200, [{ id: 7, title: "Aurora" }, { id: 8, title: "Pelagos" }]];
        if (path === "/filters") {
            // Attached to a lowest category, and there for all above it. An unknown category is refused.
            const asked = url.searchParams.get("categoryId");
            if (asked && !categories.some(c => String(c.id) === asked)) return [404, { status: 404 }];
            const within = asked ? categories.filter(c => String(c.id) === asked || String(c.parent) === asked) : categories;
            return [200, features.filter(f => within.some(c => c.id === f.category)).map(({ title, values }) => ({ title, values }))];
        }

        if (method === "POST" && path === "/carts") return [201, cart(token)];
        if (method === "POST" && path === "/carts/mine") {
            if (!token) return [401];
            if (saved.length > 0) cartId = "saved-1";
            for (const id of saved.splice(0)) quantities.set(id, (quantities.get(id) ?? 0) + 1);
            return [200, cart(token)];
        }
        if (method === "GET" && path === "/carts/cart-1") return [200, cart(token)];
        if (method === "PUT" && path === "/carts/cart-1/choices") {
            choices = body;
            return [200, cart(token)];
        }
        if (method === "POST" && path === "/carts/cart-1/codes") {
            const code = body.code.trim().toUpperCase();
            if (!["SAVE10", "LATER"].includes(code)) return [400, { detail: "This code is not valid." }];
            codes.push(code);
            return [200, cart(token)];
        }
        if (method === "DELETE" && path.startsWith("/carts/cart-1/codes/")) {
            codes = codes.filter(c => c !== path.split("/").at(-1));
            return [200, cart(token)];
        }
        if (path === "/carts/cart-1/points/7") {
            redeemed = method === "PUT";
            return [200, cart(token)];
        }
        if (path === "/account/security/email/confirm") return body.code === "right" ? [204] : [400, { status: 400, detail: "Invalid token." }];
        if (path.startsWith("/account/security")) return token ? security(`${method} ${path.replace("/account/security", "")}`, body) : [401];
        if (path.startsWith("/account/orders")) {
            if (!token) return [401];
            if (path === "/account/orders") {
                const items = orders.map(({ id, placedAt, total, status }) => ({ id, placedAt, total, status, quantity: 1, titles: ["Aurora One"] }));
                return [200, { items, totalCount: 3, page: 1, totalPages: 1 }];
            }
            const [, , , id, step] = path.split("/");
            const order = orders.find(o => String(o.id) === id);
            if (!order) return [404, { status: 404 }];
            if (!step) return [200, order];
            if (step === "cancel" ? !order.canCancel : !order.canReturn) return [400, { status: 400, detail: "This order can no longer be changed." }];
            Object.assign(order, { status: step === "cancel" ? "Cancelled" : "ReturnRequested", canCancel: false, canReturn: false });
            return [204];
        }
        if (/^\/products\/\d+\/reviews$/.test(path)) return list([]);
        if (path.startsWith("/account/reviews/")) return token ? [200, { canReview: false, review: null }] : [401];
        if (path === "/products/by-id") return [200, []];
        if (path === "/account/wishes") return token ? [200, []] : [401];
        if (path === "/account/addresses") return token ? [200, []] : [401];
        if (path === "/account") return token ? [200, account()] : [401];
        if (path === "/account/news") {
            wantsNews = body.wanted;
            return [200, account()];
        }
        if (path === "/account/news/stop") return body.key === "RIGHT" ? [204] : [400, { status: 400, detail: "This link does not work." }];
        if (path === "/account/birthday") {
            birthday = body.birthday;
            return [200, account()];
        }
        if (method === "POST" && path === "/carts/cart-1/items") {
            quantities.set(body.productId, (quantities.get(body.productId) ?? 0) + (body.quantity ?? 1));
            return [200, cart(token)];
        }
        if (method === "DELETE" && path.startsWith("/carts/cart-1/items/")) {
            const id = Number(path.split("/").at(-1));
            const left = (quantities.get(id) ?? 0) - Number(url.searchParams.get("quantity") ?? 1);
            if (left > 0) quantities.set(id, left);
            else quantities.delete(id);
            return [200, cart(token)];
        }
        if (path === "/auth/login")
            return body.password === "Passw0rd!" ? [200, { accessToken: "token-1", refreshToken: "refresh-1", expiresIn: 3600 }] : [401];
        if (path === "/auth/refresh") return [200, { accessToken: "token-2", refreshToken: "refresh-2", expiresIn: 3600 }];
        if (path === "/auth/forgot-password" || path === "/auth/reset-password") return [204];
        if (path === "/auth/register") return [204];
        if (path === "/auth/logout") return token ? [204] : [401];
        if (path === "/orders") {
            if (token && !["Bearer token-1", "Bearer token-2"].includes(token)) return [401];
            quantities.clear();
            return [201, { id: 42 }];
        }
        return [404, { status: 404 }];
    }

    vi.stubGlobal("fetch", async (input: string, init: RequestInit = {}) => {
        const url = new URL(input, "http://shop");
        const method = init.method ?? "GET";
        const body = init.body ? JSON.parse(init.body as string) : undefined;
        const token = new Headers(init.headers).get("Authorization");
        requests.push({ call: `${method} ${url.pathname}${url.search}`, body, token });
        const [status, reply] = answer(method, url, body, token);
        return new Response(reply === undefined ? null : JSON.stringify(reply), { status });
    });

    return { requests, calls: () => requests.map(r => r.call) };
}
