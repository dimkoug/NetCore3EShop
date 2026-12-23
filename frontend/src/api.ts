// Calls to ShopProject.Api. nginx forwards /api to it, so everything has one address and needs no CORS.
import { useCallback, useEffect, useState } from "react";

/** The offer price is what everyone pays now, or null if that is the normal price. */
export interface Priced { price: number; offerPrice: number | null }
export interface ProductSummary extends Priced { id: number; title: string; brand: string; picture: string; soldOut?: boolean; hasVariants?: boolean }
export interface ProductList { items: ProductSummary[]; totalCount: number; page: number; totalPages: number }
export interface ProductDetails extends Priced {
    id: number; title: string; brand: string; description: string | null; pictures: string[];
    features: { name: string; value: string }[]; related: ProductSummary[]; categoryId: number | null; deliveryOptions: DeliveryOption[];
    soldOut?: boolean;
    boughtTogether?: ProductSummary[];
    /** What can be chosen instead, this product included. */
    variants?: Variant[];
    rating?: { average: number; count: number } | null;
    /** Only when they are few. */
    left?: number | null;
}
export interface DeliveryOption { method: Delivery; cost: number }
/** Offers and featured products are at most twelve each, the best offers first. */
export interface Home { departments: Department[]; offers: ProductSummary[]; featured: ProductSummary[] }
export interface Department { id: number; title: string; categories: { id: number; title: string; picture: string }[] }
export interface Category { id: number; title: string; children: Category[] }
export interface Filter { title: string; values: string[] }
export interface Brand { id: number; title: string }
export interface Security { twoFactor: boolean; twoFactorRequired: boolean; emailConfirmed: boolean; recoveryCodesLeft: number }

/** Texts of owners are plain text, whatever is in them. A day has no time: 2026-12-20. */
export interface ContentSummary { id: number; title: string; excerpt: string; picture: string | null; date: string }
export interface ContentDetails { id: number; title: string; text: string; pictures: string[]; date: string }
/** Start and end are as the owner typed them, in the time of the place. */
export interface EventTimes { start: string; end: string; location: string | null; over: boolean }
export type EventSummary = Omit<ContentSummary, "date"> & EventTimes;
export type EventDetails = Omit<ContentDetails, "date"> & EventTimes;
export interface ContentList<T> { items: T[]; totalCount: number; page: number; totalPages: number }
export interface BlogCategory { id: number; title: string }
export interface PublicOffer { id: number; title: string; description: string; end: string }
export interface Banner { id: number; text: string | null; url: string | null; picture: string | null }
/** `left` is how many there are, if that is not enough. */
export interface CartLine { productId: number; title: string; price: number; quantity: number; subtotal: number; left?: number | null }
export type Delivery = "Standard" | "Express";
export type Payment = "BankTransfer" | "CashOnDelivery";
export interface Choices { delivery: Delivery; payment: Payment; useCredit: boolean }
export interface CartOffer { title: string; effect: "Price" | "Delivery" | "Gift" | "Cashback" | "Referral"; amount: number }

/** The server works out all amounts. `points` and `credit` are null while nobody is signed in. */
export interface Cart {
    id: string; lines: CartLine[]; subtotal: number; offers: CartOffer[]; delivery: number; total: number;
    creditUsed: number; amountDue: number; gifts: { productId: number; title: string }[];
    codes: { code: string; applied: boolean }[]; deliveryMethod: Delivery; payment: Payment; useCredit: boolean;
    deliveryOptions: DeliveryOption[];
    /** Addresses by the id of the product. */
    pictures: Record<number, string>;
    pointsOffers: { offerId: number; title: string; points: number; chosen: boolean; affordable: boolean }[];
    points: number | null; credit: number | null;
}
export const emptyCart: Cart = {
    id: "", lines: [], subtotal: 0, offers: [], delivery: 0, total: 0, creditUsed: 0, amountDue: 0, gifts: [], codes: [],
    deliveryMethod: "Standard", payment: "BankTransfer", useCredit: false, deliveryOptions: [], pictures: {}, pointsOffers: [],
    points: null, credit: null,
};
export type OrderStatus = "Received" | "Sent" | "Delivered" | "ReturnRequested" | "Returned" | "Cancelled";
/** What was ordered, with the titles and prices of that moment. */
export interface OrderContent {
    lines: CartLine[]; offers: CartOffer[]; deliveryCost: number; delivery: Delivery; payment: Payment; creditUsed: number; amountDue: number;
}
export interface MyOrderSummary { id: number; placedAt: string; total: number; status: OrderStatus; quantity: number; titles: string[] }
export interface Address {
    firstName: string; lastName: string; addressLine1: string; addressLine2: string | null; zipCode: string; city: string; state: string | null;
    country: string; email: string; phoneNumber: string | null;
}
export interface Variant { id: number; title: string; soldOut: boolean; values: { name: string; value: string }[] }
export interface Review { id: number; name: string; stars: number; text: string | null; writtenAt: string }
export type ReviewStatus = "Waiting" | "Approved" | "Refused";
export interface MyReview { canReview: boolean; review: (Omit<Review, "writtenAt"> & { status: ReviewStatus }) | null }
export type SavedAddress = Address & { id: number };
export interface MyOrder {
    id: number; placedAt: string; total: number; status: OrderStatus; deliveredAt: string | null; canCancel: boolean; canReturn: boolean;
    address: Address; content: OrderContent | null;
}

export interface Account { points: number; credit: number; referralCode: string; birthday: string | null; groups: string[]; wantsNews: boolean; email: string; roles: string[] }

/** A refused or failed request. The message can be shown to the visitor. */
export class ApiError extends Error {
    /** `reason` is a word for the program, `fields` are the messages by the name of the field they are about. */
    constructor(readonly status: number, message: string, readonly reason?: string, readonly fields: Record<string, string> = {}) {
        super(message);
    }
}

/** Answers with the access token, after renewing it if it is about to expire. */
export type Token = () => Promise<string>;

export interface Options { method?: string; body?: unknown; token?: Token; signal?: AbortSignal }

export async function request<T>(path: string, { method = "GET", body, token, signal }: Options = {}): Promise<T> {
    const headers: Record<string, string> = { Accept: "application/json" };
    // The browser itself describes a form with files, including the mark between its parts.
    const isForm = body instanceof FormData;
    if (body !== undefined && !isForm) headers["Content-Type"] = "application/json";
    if (token) headers["Authorization"] = `Bearer ${await token()}`;

    const response = await fetch(`/api${path}`, {
        method, headers, signal, body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
    });
    const text = await response.text();
    if (!response.ok) throw problem(response.status, text);
    return (text ? JSON.parse(text) : undefined) as T;
}

/** Takes the explanation out of a "problem details" answer. */
function problem(status: number, text: string) {
    try {
        const { detail, reason, errors = {} } = JSON.parse(text) as { detail?: string; reason?: string; errors?: Record<string, string[]> };
        // The server writes "Title" or, for a value it could not read, "$.title".
        const fields = Object.fromEntries(Object.entries(errors).map(([name, messages]) =>
            [name.replace(/^\$\./, "").replace(/^./, first => first.toLowerCase()), messages.join(" ")]));
        const message = Object.values(fields).join(" ") || detail;
        if (message) return new ApiError(status, message, reason, fields);
    } catch { /* not JSON, for example an error page of nginx */ }
    return new ApiError(status, unknownReason);
}
const unknownReason = "Something went wrong. Please try again.";

/** Loads something to show. While the next address loads, the previous data stays available. */
export function useApi<T>(path: string, token?: Token) {
    return useLoaded(path, useCallback((signal: AbortSignal) => request<T>(path, { signal, token }), [path, token]));
}

/** `path` says what `load` loads, or is null while there is nothing to load. */
export function useLoaded<T>(path: string | null, load: (signal: AbortSignal) => Promise<T>) {
    const [attempt, setAttempt] = useState(0);
    const [state, setState] = useState<{ key?: string; data?: T; error?: ApiError }>({});
    const key = `${attempt} ${path}`;

    useEffect(() => {
        if (path === null) return;
        const controller = new AbortController();
        load(controller.signal).then(
            data => setState({ key, data }),
            error => {
                if (controller.signal.aborted) return;
                setState({ key, error: error instanceof ApiError ? error : new ApiError(0, unknownReason) });
            });
        return () => controller.abort();
    }, [key, path, load]);

    const loading = path !== null && state.key !== key;
    return {
        data: state.data, loading, error: loading ? undefined : state.error,
        retry: useCallback(() => setAttempt(n => n + 1), []),
    };
}

const euro = new Intl.NumberFormat("en-IE", { style: "currency", currency: "EUR" });
export const money = (amount: number) => euro.format(amount);
