import { vi } from "vitest";
import { fakeApi } from "./fakeApi";
import { sales, salesAnswer, type Item } from "./fakeSales";

type Reply = [status: number, body?: unknown];
interface Node { id: number; title: string; published: boolean; deleted: boolean; children: Node[] }

const pageSize = 50;
const named = (count: number, name: string, more: object = {}): Item[] =>
    Array.from({ length: count }, (_, i) => ({ id: i + 1, title: `${name} ${i + 1}`, published: true, deleted: false, ...more }));

/** Signed in as the owner, as if the page had been reloaded. */
export function rememberOwner(roles = ["Owner"]) {
    sessionStorage.setItem("session", JSON.stringify({
        email: "owner@example.com", accessToken: "token-1", refreshToken: "refresh-1", expiresAt: Date.now() + 3_600_000, roles,
    }));
}

interface Setup {
    overrides?: Record<string, (body: any) => Reply | Promise<Reply>>;
    roles?: string[];
    /** Signing in then needs the code 123456 or the recovery code AAAA-BBBB. */
    twoStep?: boolean;
    /** The API refuses owners without two-step sign-in, and this one has it or not. */
    required?: { twoFactor: boolean };
}

/** The shop's fake API with the management part of ShopProject.Api in front of it. */
export function fakeManageApi({ overrides = {}, roles = ["Owner"], twoStep = false, required }: Setup = {}) {
    const requests: { call: string; body: any }[] = [];
    let ended = false;
    const shop = fakeApi({
        "GET /account": () => [200, { points: 0, credit: 0, referralCode: "X", birthday: null, wantsNews: false, groups: [], email: "owner@example.com", roles }],
        ...(required && { "GET /account/security": () => [200, { ...required, recoveryCodesLeft: 0, emailConfirmed: true, twoFactorRequired: true }] }),
    });
    const shopFetch = globalThis.fetch;

    const text = "Some text";
    const vouchers = [{ code: "USED1", usedAt: "2026-12-21T09:05:00Z" }, { code: "FREE1", usedAt: null }] as { code: string; usedAt: string | null }[];
    const prices = [{ productId: 1, title: "Product 1", price: 1299.5, offerPrice: 999 }];
    const stored: Record<string, Item[]> = {
        ...sales(),
        "loyalty-levels": [{ id: 1, title: "Gold", minSpend: 500 }],
        brands: named(120, "Brand"),
        tags: named(3, "Tag"),
        "event-locations": named(2, "Hall"),
        appointments: named(1, "Meeting", { description: text, startDate: "2026-12-24T10:30:15" }),
        media: [{ id: 1, mediaPath: "photo.png", published: true, deleted: false }],
        banners: [{ id: 1, location: "TOP", url: "/products", order: 7, code: null, imagePath: "banner.png", published: true, deleted: false }],
        "press-releases": named(1, "Release", { description: text, mediaPath: null }),
        "blog-categories": named(3, "Topic", { parentId: null, parentTitle: null, hero: null, order: 0 }),
        "blog-posts": named(1, "Post", { description: text, order: 4, selectedCategories: [1], selectedTags: [2], newMedia: [] }),
        events: named(1, "Concert", {
            description: text, eventLocationId: 2, eventLocationTitle: "Hall 2", startDate: "2026-12-24T20:00:00",
            endDate: "2026-12-24T23:00:00", selectedTags: [], newMedia: [],
        }),
        products: named(30, "Product", {
            description: null, parentId: null, parentTitle: null, brandId: 1, brandTitle: "Brand 1", hero: "/images/demo/tee.svg", price: 1299.5,
            offerPrice: null, stock: null, variantOfId: null, order: 3, featured: true, selectedCategories: [2], selectedTags: [1], newMedia: [],
            media: [{ id: 1, mediaPath: "photo.png" }], attributes: [], children: [],
        }).map(p => p.id === 1 ? { ...p, children: [{ id: 30, title: "Product 30", parentId: 1, price: 5, published: true, deleted: false }] } : p),
        "shop-categories": ["Clothing", "Shoes", "Shirts", "Hats", "Home", "Coffee", "Old"].map((title, i) => ({
            id: i + 1, title, parentId: null, parentTitle: null, hero: null, order: 0, published: true, deleted: false,
            features: title === "Shoes" ? [{ id: 1, title: "Colour", published: true, deleted: false, selectedCategories: [2], attributes: [{ id: 1, title: "Black" }] }] : [],
        })),
        features: named(1, "", { title: "Colour", selectedCategories: [2], attributes: [{ id: 1, title: "Black" }, { id: 2, title: "Red" }] }),
        "feature-attributes": ["Black", "Red"].map((title, i) => ({
            id: i + 1, title, featureId: 1, featureTitle: "Colour", published: true, deleted: false,
        })),
    };
    const node = (id: number, children: Node[] = [], more = {}): Node =>
        ({ id, title: String(stored["shop-categories"]![id - 1]!.title), published: true, deleted: false, children, ...more });
    const tree = [node(1, [node(2), node(3), node(4, [], { published: false })]), node(5, [node(6)]), node(7, [], { deleted: true })];
    const inOrder = (nodes: Node[]): Node[] => nodes.flatMap(n => [n, ...inOrder(n.children)]);

    function answer(method: string, url: URL, body: any): Reply {
        const [section = "", id, ...rest] = url.pathname.replace("/api/manage/", "").split("/");
        if (section === "uploads") return [200, { name: "stored.png", url: "/uploaded_files/stored.png" }];
        if (["orders", "customers", "offers"].includes(section)) {
            if (section === "offers" && rest[0] === "prices") {
                if (method === "GET") return [200, prices];
                const at = prices.findIndex(p => p.productId === Number(rest[1])), product = stored.products!.find(p => p.id === Number(rest[1]))!;
                if (method === "DELETE") prices.splice(at, 1);
                else if (body.price >= Number(product.price)) return [400, { status: 400, detail: "The special price has to be below the normal price of 1299.50." }];
                else prices.splice(at < 0 ? prices.length : at, at < 0 ? 0 : 1, { productId: product.id, title: String(product.title), price: 1299.5, offerPrice: body.price });
                return [204];
            }
            const reply = salesAnswer(stored, vouchers, method, [section, id!, ...rest], url, body);
            if (reply) return reply;
        }
        const items = stored[section];
        if (section === "shop-categories" && id === "tree") return [200, tree];
        if (section === "shop-categories" && id === "options")
            return [200, inOrder(tree).map(({ id, title, children }) => ({ id, title, lowest: children.length === 0 }))];
        if (section === "shop-categories" && rest[0] === "move") return [204];
        if (section === "products" && rest[0] === "stock") {
            const product = items!.find(i => i.id === Number(id))!;
            if (product.stock !== body.expected) return [400, { status: 400, detail: "The stock has changed in the meantime. Look at it again." }];
            product.stock = body.stock;
            return [204];
        }
        if (section === "products" && rest[0] === "attributes") {
            const product = items!.find(i => i.id === Number(id))! as Item & { attributes: { featureAttributeId: number }[] };
            const value = stored["feature-attributes"]!.find(a => a.id === body?.featureAttributeId);
            product.attributes = value
                ? [...product.attributes, { featureAttributeId: value.id, featureTitle: value.featureTitle, title: value.title } as never]
                : product.attributes.filter(a => a.featureAttributeId !== Number(rest[1]));
            return [204];
        }
        if (!items || rest.length) return [404, { status: 404 }];

        if (id === "options") {
            const ids = url.searchParams.getAll("ids").map(Number), q = url.searchParams.get("q")?.toLowerCase() ?? "";
            const found = ids.length ? items.filter(i => ids.includes(i.id)) : items.filter(i => String(i.title).toLowerCase().includes(q));
            return [200, found.slice(0, section === "products" ? 20 : undefined).map(i => ({ id: i.id, title: i.title }))];
        }
        if (id === undefined && method === "GET") {
            const page = Number(url.searchParams.get("page") ?? 1), q = url.searchParams.get("q")?.toLowerCase() ?? "";
            const found = q ? items.filter(i => String(i.title).toLowerCase().includes(q)) : items;
            return [200, {
                items: found.slice((page - 1) * pageSize, page * pageSize), totalCount: found.length, page, totalPages: Math.ceil(found.length / pageSize),
            }];
        }
        if (id === undefined) {
            const added = { ...body, id: Math.max(0, ...items.map(i => i.id)) + 1 };
            items.push(added);
            return [201, { id: added.id }];
        }
        const index = items.findIndex(i => i.id === Number(id));
        if (index < 0) return [404, { status: 404 }];
        if (method === "GET") return [200, items[index]];
        if (method === "PUT") {
            const stored = items[index]!;
            const next: Item = { ...body, id: Number(id) };
            // Like the real one: null keeps the picture, an empty text takes it away.
            for (const field of ["hero", "imagePath", "mediaPath"])
                if (field in body) next[field] = body[field] === "" ? null : body[field] ?? stored[field];
            items[index] = next;
        }
        else items.splice(index, 1);
        return [204];
    }

    vi.stubGlobal("fetch", async (input: string, init: RequestInit = {}) => {
        const url = new URL(input, "http://shop");
        const method = init.method ?? "GET";
        const send = ([status, reply]: Reply) => new Response(reply === undefined ? null : JSON.stringify(reply), { status });

        if (url.pathname === "/api/auth/login") {
            const { password, code, recoveryCode } = JSON.parse(init.body as string);
            requests.push({ call: "POST /api/auth/login", body: JSON.parse(init.body as string) });
            if (password === "Passw0rd!" && twoStep && code !== "123456" && recoveryCode !== "AAAA-BBBB")
                return send([401, code || recoveryCode
                    ? { reason: "code-wrong", detail: "This code is not right." }
                    : { reason: "code-required", detail: "Enter the code from your authenticator app." }]);
            if (password === "Passw0rd!") ended = false;
        }
        if (!url.pathname.startsWith("/api/manage/")) return shopFetch(input, init);

        const body = init.body instanceof FormData ? init.body : init.body ? JSON.parse(init.body as string) : undefined;
        requests.push({ call: `${method} ${url.pathname}${url.search}`, body });
        if (ended || !new Headers(init.headers).get("Authorization")?.startsWith("Bearer token-")) return send([401]);
        const override = overrides[`${method} ${url.pathname.replace("/api/manage", "")}`];
        return send(override ? await override(body) : answer(method, url, body));
    });

    return {
        requests, stored, vouchers, shop, tree,
        calls: () => requests.map(r => r.call),
        /** What was sent, for example by "PUT /api/manage/brands/1". */
        sent: (call: string) => requests.filter(r => r.call === call).map(r => r.body),
        /** From now on the sign-in is refused, until the owner signs in again. */
        endSession: () => { ended = true; },
    };
}
