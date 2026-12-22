// What the whole shop shares: the visitor's cart, who is signed in, and the last message.
import { createContext, use, useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { ApiError, emptyCart, request, type Cart, type Choices, type Token } from "./api";

interface Session { email: string; accessToken: string; refreshToken: string; expiresAt: number }
interface Tokens { accessToken: string; refreshToken: string; expiresIn: number }
interface Notice { kind: "status" | "alert"; text: string; toCart?: boolean }

const cartKey = "cart";
const sessionKey = "session";

function useShopState() {
    const [cart, setCart] = useState<Cart>();
    const [session, setSession] = useState<Session | null>(storedSession);
    const [notice, setNotice] = useState<Notice | null>(null);

    // Sent with every request about the cart, because some offers are for certain customers.
    const token = useMemo(() => session ? tokenOf(session) : undefined, [session]);

    // The id is kept as a promise: two quick clicks must not create two carts.
    const cartId = useRef<Promise<string> | null>(null);

    const getCartId = useCallback(() => cartId.current ??= (async () => {
        const known = localStorage.getItem(cartKey);
        if (known) return known;
        const { id } = await request<Cart>("/carts", { method: "POST" });
        localStorage.setItem(cartKey, id);
        return id;
    })().catch(error => {
        cartId.current = null;
        throw error;
    }), []);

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
            setCart(await send(await getCartId()));
            setNotice(done ?? null);
            return true;
        } catch (error) {
            setNotice({ kind: "alert", text: messageOf(error) });
            return false;
        }
    }, [getCartId]);

    const addToCart = useCallback((product: { id: number; title: string }, quiet = false) => change(
        id => request<Cart>(`/carts/${id}/items`, { method: "POST", token, body: { productId: product.id } }),
        quiet ? undefined : { kind: "status", text: `${product.title} is in your cart.`, toCart: true }), [change, token]);

    const removeOne = useCallback((productId: number) => change(
        id => request<Cart>(`/carts/${id}/items/${productId}`, { method: "DELETE", token })), [change, token]);

    const choose = useCallback((choices: Choices) => change(
        id => request<Cart>(`/carts/${id}/choices`, { method: "PUT", token, body: choices })), [change, token]);

    const enterCode = useCallback((code: string) => change(
        id => request<Cart>(`/carts/${id}/codes`, { method: "POST", token, body: { code } })), [change, token]);

    const removeCode = useCallback((code: string) => change(
        id => request<Cart>(`/carts/${id}/codes/${encodeURIComponent(code)}`, { method: "DELETE", token })), [change, token]);

    /** Chooses, or no longer chooses, an offer that costs points. */
    const redeem = useCallback((offerId: number, use: boolean) => change(
        id => request<Cart>(`/carts/${id}/points/${offerId}`, { method: use ? "PUT" : "DELETE", token })), [change, token]);

    const signIn = useCallback(async (email: string, password: string) => {
        const next = sessionWith(email, await request<Tokens>("/auth/login", { method: "POST", body: { email, password } }));
        store(next);
        setSession(next);
    }, []);

    const signOut = useCallback(() => {
        sessionStorage.removeItem(sessionKey);
        setSession(null);
    }, []);

    return useMemo(
        () => ({
            cart, session, token, notice, setNotice, addToCart, removeOne, choose, enterCode, removeCode, redeem, reloadCart, signIn, signOut,
        }),
        [cart, session, token, notice, addToCart, removeOne, choose, enterCode, removeCode, redeem, reloadCart, signIn, signOut]);
}

const sessionWith = (email: string, { accessToken, refreshToken, expiresIn }: Tokens): Session =>
    ({ email, accessToken, refreshToken, expiresAt: Date.now() + expiresIn * 1000 });

/** Only for this browser tab, so that a shared computer does not stay signed in. */
const store = (session: Session) => sessionStorage.setItem(sessionKey, JSON.stringify(session));

/** Renews the access token when a request needs it. A timer would not run while the computer sleeps. */
function tokenOf(session: Session): Token {
    let current = session;
    let renewal: Promise<void> | null = null; // shared, so that several requests at once renew only once

    async function renew() {
        try {
            const next = sessionWith(session.email, await request<Tokens>(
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
        return session?.refreshToken ? session : null;
    } catch {
        return null;
    }
}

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
