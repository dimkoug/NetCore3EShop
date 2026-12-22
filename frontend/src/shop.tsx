// What the whole shop shares: the visitor's cart, who is signed in, and the last message.
import { createContext, use, useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { ApiError, request, type Cart } from "./api";

interface Session { email: string; token: string; expiresAt: number }
interface Notice { kind: "status" | "alert"; text: string; toCart?: boolean }

const cartKey = "cart";
const sessionKey = "session";

function useShopState() {
    const [cart, setCart] = useState<Cart>();
    const [session, setSession] = useState<Session | null>(storedSession);
    const [notice, setNotice] = useState<Notice | null>(null);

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
        setCart(id ? await request<Cart>(`/carts/${id}`) : { id: "", lines: [], total: 0 });
    }, []);

    useEffect(() => {
        reloadCart().catch(() => setNotice({ kind: "alert", text: "Your cart could not be loaded. Reload the page to try again." }));
    }, [reloadCart]);

    /** Runs a change to the cart and shows the reason if it is refused. */
    const change = useCallback(async (send: (cart: string) => Promise<Cart>, done?: Notice) => {
        try {
            setCart(await send(await getCartId()));
            setNotice(done ?? null);
        } catch (error) {
            setNotice({ kind: "alert", text: messageOf(error) });
        }
    }, [getCartId]);

    const addToCart = useCallback((product: { id: number; title: string }, quiet = false) => change(
        id => request<Cart>(`/carts/${id}/items`, { method: "POST", body: { productId: product.id } }),
        quiet ? undefined : { kind: "status", text: `${product.title} is in your cart.`, toCart: true }), [change]);

    const removeOne = useCallback((productId: number) => change(
        id => request<Cart>(`/carts/${id}/items/${productId}`, { method: "DELETE" })), [change]);

    const signIn = useCallback(async (email: string, password: string) => {
        const { accessToken, expiresIn } = await request<{ accessToken: string; expiresIn: number }>(
            "/auth/login", { method: "POST", body: { email, password } });
        const next = { email, token: accessToken, expiresAt: Date.now() + expiresIn * 1000 };
        // Only for this browser tab, so that a shared computer does not stay signed in.
        sessionStorage.setItem(sessionKey, JSON.stringify(next));
        setSession(next);
    }, []);

    const signOut = useCallback(() => {
        sessionStorage.removeItem(sessionKey);
        setSession(null);
    }, []);

    return useMemo(
        () => ({ cart, session, notice, setNotice, addToCart, removeOne, reloadCart, signIn, signOut }),
        [cart, session, notice, addToCart, removeOne, reloadCart, signIn, signOut]);
}

function storedSession(): Session | null {
    try {
        const session = JSON.parse(sessionStorage.getItem(sessionKey) ?? "null") as Session | null;
        return session && session.expiresAt > Date.now() ? session : null;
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
