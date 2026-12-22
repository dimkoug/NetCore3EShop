// Calls to ShopProject.Api. nginx forwards /api to it, so everything has one address and needs no CORS.
import { useCallback, useEffect, useState } from "react";

export interface ProductSummary { id: number; title: string; brand: string; price: number; picture: string }
export interface ProductList { items: ProductSummary[]; totalCount: number; page: number; totalPages: number }
export interface ProductDetails {
    id: number; title: string; brand: string; description: string | null; price: number; pictures: string[];
    features: { name: string; value: string }[]; related: ProductSummary[];
}
export interface Category { id: number; title: string; children: Category[] }
export interface Filter { title: string; values: string[] }
export interface CartLine { productId: number; title: string; price: number; quantity: number; subtotal: number }
export interface Cart { id: string; lines: CartLine[]; total: number }

/** A refused or failed request. The message can be shown to the visitor. */
export class ApiError extends Error {
    constructor(readonly status: number, message: string) {
        super(message);
    }
}

interface Options { method?: string; body?: unknown; token?: string; signal?: AbortSignal }

export async function request<T>(path: string, { method = "GET", body, token, signal }: Options = {}): Promise<T> {
    const headers: Record<string, string> = { Accept: "application/json" };
    if (body !== undefined) headers["Content-Type"] = "application/json";
    if (token) headers["Authorization"] = `Bearer ${token}`;

    const response = await fetch(`/api${path}`, {
        method, headers, signal, body: body === undefined ? undefined : JSON.stringify(body),
    });
    const text = await response.text();
    if (!response.ok) throw new ApiError(response.status, reason(text));
    return (text ? JSON.parse(text) : undefined) as T;
}

/** Takes the explanation out of a "problem details" answer. */
function reason(text: string) {
    try {
        const problem = JSON.parse(text) as { detail?: string; errors?: Record<string, string[]> };
        const errors = Object.values(problem.errors ?? {}).flat();
        if (errors.length) return errors.join(" ");
        if (problem.detail) return problem.detail;
    } catch { /* not JSON, for example an error page of nginx */ }
    return "Something went wrong. Please try again.";
}

/** Loads something to show. While the next address loads, the previous data stays available. */
export function useApi<T>(path: string) {
    const [attempt, setAttempt] = useState(0);
    const [state, setState] = useState<{ key?: string; data?: T; error?: ApiError }>({});
    const key = `${attempt} ${path}`;

    useEffect(() => {
        const controller = new AbortController();
        request<T>(path, { signal: controller.signal }).then(
            data => setState({ key, data }),
            error => {
                if (controller.signal.aborted) return;
                setState({ key, error: error instanceof ApiError ? error : new ApiError(0, reason("")) });
            });
        return () => controller.abort();
    }, [key, path]);

    const loading = state.key !== key;
    return {
        data: state.data, loading, error: loading ? undefined : state.error,
        retry: useCallback(() => setAttempt(n => n + 1), []),
    };
}

const euro = new Intl.NumberFormat("en-IE", { style: "currency", currency: "EUR" });
export const money = (amount: number) => euro.format(amount);
