import { useState, type FormEvent } from "react";
import { Link, Navigate, useLocation, useNavigate } from "react-router";
import { ApiError, request } from "../api";
import { CartTotals } from "../components/CartTotals";
import { Field, FormError } from "../components/Form";
import { messageOf, useShop } from "../shop";

export function CheckoutPage() {
    const { cart, session, signOut, reloadCart } = useShop();
    const navigate = useNavigate();
    const [error, setError] = useState("");
    const [expired, setExpired] = useState(false);
    const [busy, setBusy] = useState(false);

    if (!session) return <Navigate to="/sign-in" replace state={{ from: "/checkout", expired }} />;
    if (!cart) return null;
    if (cart.lines.length === 0 && !busy) return <Navigate to="/cart" replace />;

    // Not a form action: React empties the form after one, and a refused order must keep what was typed.
    async function placeOrder(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const details = Object.fromEntries(new FormData(event.currentTarget));
        setBusy(true);
        setError("");
        try {
            const { id } = await request<{ id: number }>(
                "/orders", { method: "POST", token: session!.token, body: { ...details, cartId: cart!.id, expectedTotal: cart!.total } });
            navigate("/order-placed", { replace: true, state: { id } });
            // The order is placed, so a failure here must not look like a failed order.
            await reloadCart().catch(() => {});
        } catch (e) {
            setBusy(false);
            if (e instanceof ApiError && e.status === 401) {
                setExpired(true);
                signOut();
            } else {
                setError(messageOf(e));
                // An offer may have ended: show the price as it is now.
                await reloadCart().catch(() => {});
            }
        }
    }

    return (
        <form onSubmit={placeOrder} className="mx-auto max-w-2xl">
            <title>Checkout - Asp Core E-shop</title>
            <h1 className="mb-6">Checkout</h1>
            <div className="grid gap-4 sm:grid-cols-2">
                <Field label="First name" name="firstName" autoComplete="given-name" />
                <Field label="Last name" name="lastName" autoComplete="family-name" />
                <Field label="Email" name="email" type="email" autoComplete="email" defaultValue={session.email} />
                <Field label="Phone number" name="phoneNumber" type="tel" autoComplete="tel" optional />
                <Field label="Address" name="addressLine1" autoComplete="address-line1" className="sm:col-span-2" />
                <Field label="Address line 2" name="addressLine2" autoComplete="address-line2" optional className="sm:col-span-2" />
                <Field label="Zip code" name="zipCode" autoComplete="postal-code" />
                <Field label="City" name="city" autoComplete="address-level2" />
                <Field label="State" name="state" autoComplete="address-level1" optional />
                <Field label="Country" name="country" autoComplete="country-name" />
            </div>
            <div className="mt-8 space-y-4">
                <FormError message={error} />
                <CartTotals cart={cart} />
                <p><Link to="/cart" className="text-link">Change delivery, payment or codes</Link></p>
                <button className="button-primary" disabled={busy}>Place order</button>
            </div>
        </form>
    );
}

export function OrderPlacedPage() {
    const id = (useLocation().state as { id?: number } | null)?.id;
    if (!id) return <Navigate to="/" replace />;
    return (
        <div className="mx-auto max-w-md py-8 text-center">
            <title>Order placed - Asp Core E-shop</title>
            <h1>Thank you!</h1>
            <p className="my-6">{`Your order number is ${id}.`}</p>
            <Link to="/" className="button-primary">Continue shopping</Link>
        </div>
    );
}
