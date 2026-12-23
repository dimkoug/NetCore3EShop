import { vi } from "vitest";

const products = [
    { id: 1, title: "Aurora One", brand: "Aurora", price: 699, offerPrice: null as number | null, picture: "/images/demo/aurora-one.svg" },
    { id: 11, title: "Pelagos Logo Tee", brand: "Pelagos", price: 19.99, offerPrice: null as number | null, picture: "/images/demo/tee.svg" },
];

const categories = [{ id: 1, title: "Clothing", parent: null }, { id: 2, title: "Shoes", parent: 1 }];
const features = [{ title: "Colour", values: ["Black", "Red"], category: 2 }];

type Reply = [status: number, body?: unknown];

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
    let birthday: string | null = null;
    const account = () => ({ points: 120, credit: 8, referralCode: "FRIEND22", birthday, groups: ["Gold"], email: "ada@example.com", roles: ["Client"] });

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
        if (path === "/categories") {
            const below = (parent: number | null): unknown[] =>
                categories.filter(c => c.parent === parent).map(({ id, title }) => ({ id, title, children: below(id) }));
            return [200, below(null)];
        }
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
        if (path === "/account") return token ? [200, account()] : [401];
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
