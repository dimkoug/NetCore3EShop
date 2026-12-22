import { useEffect, useRef, useState, type FormEvent, type ReactNode } from "react";
import { Link, Navigate, useLocation, useNavigate, useSearchParams } from "react-router";
import { ApiError, request, type Cart } from "../api";
import { deliveries, DeliveryAndPayment, payments } from "../components/CartOptions";
import { CartTotals } from "../components/CartTotals";
import { Field, FormError } from "../components/Form";
import { messageOf, useShop } from "../shop";

const titles = { account: "Account", address: "Address", delivery: "Delivery", review: "Review" };
type Step = keyof typeof titles;
type Details = Record<string, string>;

/**
 * The checkout in steps. The step is in the address bar, so that the browser's back button works; what was typed is only
 * kept while the page is open.
 */
export function CheckoutPage() {
    const { cart, session, signOut, reloadCart } = useShop();
    const navigate = useNavigate();
    const wanted = useSearchParams()[0].get("step");
    const [guest, setGuest] = useState(false);
    const [details, setDetails] = useState<Details>();
    const [error, setError] = useState("");
    const [expired, setExpired] = useState(false);
    const [busy, setBusy] = useState(false);

    if (expired) return <Navigate to="/sign-in" replace state={{ from: "/checkout", expired }} />;
    if (!cart) return null;
    if (cart.lines.length === 0 && !busy) return <Navigate to="/cart" replace />;

    // No step can be skipped, for example by reloading the last one.
    const step: Step = !session && !guest ? "account"
        : details && (wanted === "delivery" || wanted === "review") ? wanted : "address";

    async function placeOrder() {
        setBusy(true);
        setError("");
        try {
            const { id } = await request<{ id: number }>(
                "/orders", { method: "POST", token: session?.token, body: { ...details, cartId: cart!.id, expectedTotal: cart!.total } });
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
        <div className="mx-auto max-w-2xl">
            <title>Checkout - Asp Core E-shop</title>
            <h1 className="mb-4">Checkout</h1>
            <Steps current={step} signedIn={!!session} />
            {step === "account" && <AccountStep onGuest={() => setGuest(true)} />}
            {step === "address" && (
                <AddressStep details={details ?? { email: session?.email ?? "" }} onDone={typed => {
                    setDetails(typed);
                    navigate("?step=delivery");
                }} />
            )}
            {step === "delivery" && (
                <Section title="Delivery and payment">
                    <DeliveryAndPayment cart={cart} />
                    <CartTotals cart={cart} />
                    <div className="flex gap-3">
                        <button type="button" className="button-primary" onClick={() => navigate("?step=review")}>Continue</button>
                        <Link to="?step=address" className="button">Back</Link>
                    </div>
                </Section>
            )}
            {step === "review" && (
                <ReviewStep cart={cart} details={details!}>
                    <FormError message={error} />
                    <button type="button" className="button-primary" disabled={busy} onClick={placeOrder}>Place order</button>
                </ReviewStep>
            )}
        </div>
    );
}

function Steps({ current, signedIn }: { current: Step; signedIn: boolean }) {
    const steps = (Object.keys(titles) as Step[]).filter(step => step !== "account" || !signedIn);
    return (
        <ol aria-label="Checkout steps" className="mb-8 flex list-inside list-decimal flex-wrap gap-x-3 gap-y-2 text-muted sm:gap-x-6">
            {steps.map(step => (
                <li key={step} aria-current={step === current ? "step" : undefined}
                    className={step === current ? "border-b-2 border-spruce font-bold text-ink" : ""}>{titles[step]}</li>
            ))}
        </ol>
    );
}

/** Moves the focus to its title, so that screen readers notice the new step. */
function Section({ title, children }: { title: string; children: ReactNode }) {
    const heading = useRef<HTMLHeadingElement>(null);
    useEffect(() => heading.current?.focus(), []);
    return (
        <section className="space-y-6">
            <h2 ref={heading} tabIndex={-1} className="outline-none">{title}</h2>
            {children}
        </section>
    );
}

function AccountStep({ onGuest }: { onGuest: () => void }) {
    const origin = { from: "/checkout" };
    return (
        <Section title="How do you want to order?">
            <div className="space-y-3">
                <p>As a guest you only need an address. Guests do not collect points or cashback.</p>
                <button type="button" className="button-primary" onClick={onGuest}>Continue as guest</button>
            </div>
            <div className="space-y-3 border-t border-line pt-6">
                <p>With an account you collect points, and can use your credit and the offers for your account.</p>
                <div className="flex flex-wrap gap-3">
                    <Link to="/sign-in" state={origin} className="button">Sign in to your account</Link>
                    <Link to="/register" state={origin} className="button">Create an account</Link>
                </div>
            </div>
        </Section>
    );
}

function AddressStep({ details, onDone }: { details: Details; onDone: (typed: Details) => void }) {
    function onSubmit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        onDone(Object.fromEntries(new FormData(event.currentTarget)) as Details);
    }

    const field = (name: string) => ({ name, defaultValue: details[name] });
    return (
        <Section title="Address">
            <form onSubmit={onSubmit}>
                <div className="grid gap-4 sm:grid-cols-2">
                    <Field label="First name" {...field("firstName")} autoComplete="given-name" />
                    <Field label="Last name" {...field("lastName")} autoComplete="family-name" />
                    <Field label="Email" {...field("email")} type="email" autoComplete="email" />
                    <Field label="Phone number" {...field("phoneNumber")} type="tel" autoComplete="tel" optional />
                    <Field label="Address" {...field("addressLine1")} autoComplete="address-line1" className="sm:col-span-2" />
                    <Field label="Address line 2" {...field("addressLine2")} autoComplete="address-line2" optional className="sm:col-span-2" />
                    <Field label="Zip code" {...field("zipCode")} autoComplete="postal-code" />
                    <Field label="City" {...field("city")} autoComplete="address-level2" />
                    <Field label="State" {...field("state")} autoComplete="address-level1" optional />
                    <Field label="Country" {...field("country")} autoComplete="country-name" />
                </div>
                <button className="button-primary mt-8">Continue</button>
            </form>
        </Section>
    );
}

function ReviewStep({ cart, details, children }: { cart: Cart; details: Details; children: ReactNode }) {
    const address = [
        `${details.firstName} ${details.lastName}`, details.addressLine1, details.addressLine2, `${details.zipCode} ${details.city}`,
        details.state, details.country, details.email, details.phoneNumber,
    ].filter(Boolean);
    return (
        <Section title="Check your order">
            <div className="grid gap-6 sm:grid-cols-2">
                <div>
                    <address className="mb-2 not-italic">{address.map((line, i) => <div key={i}>{line}</div>)}</address>
                    <Link to="?step=address" className="text-link">Change address</Link>
                </div>
                <div>
                    <p>{`${deliveries[cart.deliveryMethod]} delivery`}</p>
                    <p className="mb-2">{payments[cart.payment]}</p>
                    <Link to="?step=delivery" className="text-link">Change delivery or payment</Link>
                </div>
            </div>
            <ul className="divide-y divide-line border-y border-line">
                {cart.lines.map(line => <li key={line.productId} className="py-2">{`${line.quantity} × ${line.title}`}</li>)}
            </ul>
            <CartTotals cart={cart} />
            <p><Link to="/cart" className="text-link">Change products or codes</Link></p>
            {children}
        </Section>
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
