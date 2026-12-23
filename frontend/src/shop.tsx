// What the whole shop shares: the visitor's cart, who is signed in, the last message and the categories.
import { createContext, use, useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { ApiError, emptyCart, request, useApi, type Account, type Cart, type CartLine, type Category, type Choices, type Token } from "./api";
import { forgetRecent } from "./recent";

interface Session { email: string; roles: string[]; accessToken: string; refreshToken: string; expiresAt: number }
export interface Tokens { accessToken: string; refreshToken: string; expiresIn: number }
interface Notice { kind: "status" | "alert"; text: string; toCart?: boolean }

const cartKey = "cart";
const sessionKey = "session";

function useShopState() {
    const [cart, setCart] = useState<Cart>();
    const [session, setSession] = useState<Session | null>(storedSession);
    const [notice, setNotice] = useState<Notice | null>(null);

    // Sent with every request about the cart, because some offers are for certain customers.
    const token = useMemo(() => session ? tokenOf(session) : undefined, [session]);

    // Kept as a promise: two quick clicks must not create two carts.
    const newCart = useRef<Promise<string> | null>(null);

    // Read anew every time, because signing in replaces the cart, perhaps in another tab.
    const getCartId = useCallback(async () => localStorage.getItem(cartKey) ?? await (newCart.current ??= (async () => {
        const { id } = await request<Cart>("/carts", { method: "POST" });
        localStorage.setItem(cartKey, id);
        return id;
    })().finally(() => newCart.current = null)), []);

    const reloadCart = useCallback(async () => {
        const id = localStorage.getItem(cartKey);
        setCart(id ? await request<Cart>(`/carts/${id}`, { token }) : emptyCart);
    }, [token]);

    useEffect(() => {
        reloadCart().catch(() => setNotice({ kind: "alert", text: "Your cart could not be loaded. Reload the page to try again." }));
    }, [reloadCart]);

    /** Runs a change to the cart and shows the reason if it is refused. Answers whether it was accepted. */
    const change = useCallback(async (send: (cart: string) => Promise<Cart>, done?: Notice) => {
        try {
            const id = await getCartId();
            const changed = await send(id);
            // Signing in, perhaps in another tab, had moved the cart. Not if this browser has a newer one by now.
            if (changed.id !== id && localStorage.getItem(cartKey) === id) localStorage.setItem(cartKey, changed.id);
            setCart(changed);
            setNotice(done ?? null);
            return true;
        } catch (error) {
            setNotice({ kind: "alert", text: messageOf(error) });
            return false;
        }
    }, [getCartId]);

    const addToCart = useCallback((product: { id: number; title: string }, { quantity = 1, quiet = false } = {}) => change(
        id => request<Cart>(`/carts/${id}/items`, { method: "POST", token, body: { productId: product.id, quantity } }),
        quiet ? undefined : { kind: "status", text: `${product.title} is in your cart.`, toCart: true }), [change, token]);

    const remove = useCallback((productId: number, quantity = 1) => change(
        id => request<Cart>(`/carts/${id}/items/${productId}${quantity > 1 ? `?quantity=${quantity}` : ""}`, { method: "DELETE", token })), [change, token]);

    /** On the list before it leaves the cart, so that it is never in neither of them. */
    const saveForLater = useCallback(({ productId, title, quantity }: CartLine) => change(async id => {
        await request(`/account/wishes/${productId}`, { method: "PUT", token });
        return request<Cart>(`/carts/${id}/items/${productId}${quantity > 1 ? `?quantity=${quantity}` : ""}`, { method: "DELETE", token });
    }, { kind: "status", text: `${title} is in your wish list.` }), [change, token]);

    const choose = useCallback((choices: Choices) => change(
        id => request<Cart>(`/carts/${id}/choices`, { method: "PUT", token, body: choices })), [change, token]);

    const enterCode = useCallback((code: string) => change(
        id => request<Cart>(`/carts/${id}/codes`, { method: "POST", token, body: { code } })), [change, token]);

    const removeCode = useCallback((code: string) => change(
        id => request<Cart>(`/carts/${id}/codes/${encodeURIComponent(code)}`, { method: "DELETE", token })), [change, token]);

    /** Chooses, or no longer chooses, an offer that costs points. */
    const redeem = useCallback((offerId: number, use: boolean) => change(
        id => request<Cart>(`/carts/${id}/points/${offerId}`, { method: use ? "PUT" : "DELETE", token })), [change, token]);

    /** `second` is what an account with two-step sign-in needs besides the password. */
    const signIn = useCallback(async (email: string, password: string, second: { code?: string; recoveryCode?: string } = {}) => {
        const tokens = await request<Tokens>("/auth/login", { method: "POST", body: { email, password, ...second } });
        const { roles } = await request<Account>("/account", { token: async () => tokens.accessToken });
        const next = sessionWith({ email, roles }, tokens);
        // Adds what the visitor collected to the cart saved with the account. If that fails, signing in can be tried again.
        await newCart.current?.catch(() => {});
        const { id } = await request<Cart>("/carts/mine", {
            method: "POST", token: async () => next.accessToken, body: { cartId: localStorage.getItem(cartKey) },
        });
        localStorage.setItem(cartKey, id);
        store(next);
        setSession(next);
    }, []);

    /** After a sign-in that is no longer accepted. The cart stays, as the same customer is about to sign in again. */
    const expire = useCallback(() => {
        sessionStorage.removeItem(sessionKey);
        setSession(null);
    }, []);

    /** After a change that ended all sign-ins, this one included, and answered with new tokens for it. */
    const renewSession = useCallback((tokens: Tokens) => {
        if (!session) return;
        const next = sessionWith(session, tokens);
        store(next);
        setSession(next);
    }, [session]);

    /** For an account that no longer exists: its cart went with it. */
    const forget = useCallback(() => {
        localStorage.removeItem(cartKey);
        forgetRecent();
        expire();
    }, [expire]);

    /** The cart stays with the account; the next visitor of this browser starts with a new one. */
    const signOut = useCallback(() => {
        // Makes copies of the tokens useless. This browser forgets them at once, also when the server cannot be reached.
        if (token) request("/auth/logout", { method: "POST", token }).catch(() => {});
        forget();
    }, [forget, token]);

    // Header, menu, footer and the paths to products all need the same tree.
    const { data, error, retry } = useApi<Category[]>("/categories");
    const categories = useMemo(() => ({ data, error, retry }), [data, error, retry]);

    return useMemo(
        () => ({
            categories, cart, session, token, notice, setNotice, addToCart, remove, saveForLater, choose, enterCode, removeCode, redeem, reloadCart, signIn, renewSession, expire, forget, signOut,
        }),
        [categories, cart, session, token, notice, addToCart, remove, saveForLater, choose, enterCode, removeCode, redeem, reloadCart, signIn, renewSession, expire, forget, signOut]);
}

const sessionWith = ({ email, roles }: Pick<Session, "email" | "roles">, { accessToken, refreshToken, expiresIn }: Tokens): Session =>
    ({ email, roles, accessToken, refreshToken, expiresAt: Date.now() + expiresIn * 1000 });

/** Only for this browser tab, so that a shared computer does not stay signed in. */
const store = (session: Session) => sessionStorage.setItem(sessionKey, JSON.stringify(session));

/** Renews the access token when a request needs it. A timer would not run while the computer sleeps. */
function tokenOf(session: Session): Token {
    let current = session;
    let renewal: Promise<void> | null = null; // shared, so that several requests at once renew only once

    async function renew() {
        try {
            const next = sessionWith(session, await request<Tokens>(
                "/auth/refresh", { method: "POST", body: { refreshToken: current.refreshToken } }));
            // Not after signing out in the meantime.
            if (sessionStorage.getItem(sessionKey) === JSON.stringify(current)) store(next);
            current = next;
        } catch (error) {
            // Refused, for example after a new password. The request then fails too, and its page asks to sign in again.
            if (!(error instanceof ApiError && error.status === 401)) throw error;
        }
    }

    return async () => {
        if (current.expiresAt - Date.now() < 60_000) await (renewal ??= renew().finally(() => renewal = null));
        return current.accessToken;
    };
}

function storedSession(): Session | null {
    try {
        const session = JSON.parse(sessionStorage.getItem(sessionKey) ?? "null") as Session | null;
        return session?.refreshToken ? { ...session, roles: session.roles ?? [] } : null;
    } catch {
        return null;
    }
}

/** Points, credit and more. A sign-in that is no longer accepted is forgotten. */
export function useAccount(token: Token) {
    const { expire } = useShop();
    const account = useApi<Account>("/account", token);
    const expired = account.error?.status === 401;
    useEffect(() => {
        if (expired) expire();
    }, [expired, expire]);
    return { ...account, expired };
}

/** Only decides what is offered. What is allowed, the server checks with every request. */
export const isOwner = (session: Session | null) => session?.roles.includes("Owner") ?? false;

export const messageOf = (error: unknown) =>
    error instanceof ApiError ? error.message : "The shop cannot be reached. Check your connection and try again.";

const ShopContext = createContext<ReturnType<typeof useShopState> | null>(null);

export function ShopProvider({ children }: { children: ReactNode }) {
    return <ShopContext value={useShopState()}>{children}</ShopContext>;
}

export function useShop() {
    const shop = use(ShopContext);
    if (!shop) throw new Error("useShop needs a ShopProvider around it");
    return shop;
}
