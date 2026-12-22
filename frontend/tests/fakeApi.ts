import { vi } from "vitest";

const products = [
    { id: 1, title: "Aurora One", brand: "Aurora", price: 699, picture: "/images/demo/aurora-one.svg" },
    { id: 11, title: "Pelagos Logo Tee", brand: "Pelagos", price: 19.99, picture: "/images/demo/tee.svg" },
];

type Reply = [status: number, body?: unknown];

/** Behaves like ShopProject.Api as far as the front end can tell. `overrides` replaces single answers. */
export function fakeApi(overrides: Record<string, () => Reply> = {}) {
    const requests: { call: string; body: any; token: string | null }[] = [];
    const quantities = new Map<number, number>();
    const cart = () => {
        const lines = [...quantities].map(([id, quantity]) => {
            const { title, price } = products.find(p => p.id === id)!;
            return { productId: id, title, price, quantity, subtotal: price * quantity };
        });
        return { id: "cart-1", lines, total: lines.reduce((sum, l) => sum + l.subtotal, 0) };
    };

    function answer(method: string, url: URL, body: any, token: string | null): Reply {
        const path = url.pathname.replace("/api", "");
        const override = overrides[`${method} ${path}`];
        if (override) return override();

        if (path === "/products") {
            const q = url.searchParams.get("q")?.toLowerCase() ?? "";
            const items = products.filter(p => p.title.toLowerCase().includes(q));
            return [200, { items, totalCount: q ? items.length : 30, page: Number(url.searchParams.get("page") ?? 1), totalPages: q ? 1 : 3 }];
        }
        if (path === "/products/1")
            return [200, {
                ...products[0], description: "A phone.", pictures: [products[0]!.picture],
                features: [{ name: "Colour", value: "Black" }], related: [products[1]],
            }];
        if (path === "/categories")
            return [200, [{ id: 1, title: "Clothing", children: [{ id: 2, title: "Shoes", children: [] }] }]];
        if (path === "/filters") return [200, [{ title: "Colour", values: ["Black", "Red"] }]];

        if (method === "POST" && path === "/carts") return [201, cart()];
        if (method === "GET" && path === "/carts/cart-1") return [200, cart()];
        if (method === "POST" && path === "/carts/cart-1/items") {
            quantities.set(body.productId, (quantities.get(body.productId) ?? 0) + 1);
            return [200, cart()];
        }
        if (method === "DELETE" && path.startsWith("/carts/cart-1/items/")) {
            const id = Number(path.split("/").at(-1));
            const left = (quantities.get(id) ?? 0) - 1;
            if (left > 0) quantities.set(id, left);
            else quantities.delete(id);
            return [200, cart()];
        }
        if (path === "/auth/login")
            return body.password === "Passw0rd!" ? [200, { accessToken: "token-1", expiresIn: 3600 }] : [401];
        if (path === "/auth/register") return [204];
        if (path === "/orders") {
            if (token !== "Bearer token-1") return [401];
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
