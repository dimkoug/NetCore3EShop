import { useEffect, useRef, useState, type FormEvent, type ReactNode } from "react";
import { Navigate, useLocation, useNavigate, useSearchParams } from "react-router";
import { ApiError, request, type Cart } from "../api";
import { deliveries, DeliveryAndPayment, payments } from "../components/CartOptions";
import { CartTotals } from "../components/CartTotals";
import { messageOf, useShop } from "../shop";
import { Button, ButtonLink, TextLink } from "../ui/Button";
import { Field, FormError } from "../ui/Field";
import { PageHeader } from "../ui/PageHeader";

const titles = { account: "Account", address: "Address", delivery: "Delivery", review: "Review" };
type Step = keyof typeof titles;
type Details = Record<string, string>;

/**
 * The checkout in steps. The step is in the address bar, so that the browser's back button works; what was typed is only
 * kept while the page is open.
 */
export function CheckoutPage() {
    const { cart, session, expire, reloadCart, token } = useShop();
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
                "/orders", { method: "POST", token, body: { ...details, cartId: cart!.id, expectedTotal: cart!.total } });
            navigate("/order-placed", { replace: true, state: { id } });
            // The order is placed, so a failure here must not look like a failed order.
            await reloadCart().catch(() => {});
        } catch (e) {
            setBusy(false);
            if (e instanceof ApiError && e.status === 401) {
                setExpired(true);
                expire();
            } else {
                setError(messageOf(e));
                // An offer may have ended: show the price as it is now.
                await reloadCart().catch(() => {});
            }
        }
    }

    return (
        <div>
            <title>Checkout - Asp Core E-shop</title>
            <PageHeader title="Checkout" />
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
                    <TwoColumns>
                        <DeliveryAndPayment cart={cart} />
                        <div className="space-y-6">
                            <CartTotals cart={cart} />
                            <div className="flex justify-end gap-3">
                                <ButtonLink to="?step=address">Back</ButtonLink>
                                <Button type="button" variant="primary" onClick={() => navigate("?step=review")}>Continue</Button>
                            </div>
                        </div>
                    </TwoColumns>
                </Section>
            )}
            {step === "review" && (
                <ReviewStep cart={cart} details={details!}>
                    <FormError message={error} />
                    <Button type="button" variant="primary" className="w-full" busy={busy} onClick={placeOrder}>Place order</Button>
                </ReviewStep>
            )}
        </div>
    );
}

function Steps({ current, signedIn }: { current: Step; signedIn: boolean }) {
    const steps = (Object.keys(titles) as Step[]).filter(step => step !== "account" || !signedIn);
    return (
        <ol aria-label="Checkout steps" className="mb-10 grid auto-cols-fr grid-flow-col gap-1.5">
            {steps.map((step, i) => (
                <li key={step} aria-current={step === current ? "step" : undefined}
                    className={`border-t-4 pt-2 [counter-increment:step] before:mr-1.5 before:content-[counter(step)] ${i > steps.indexOf(current) ? "border-line text-muted" : "border-action"} ${step === current ? "font-bold" : ""}`}>{titles[step]}</li>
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
            <div className="max-w-prose space-y-4">
                <p>As a guest you only need an address. Guests do not collect points or cashback.</p>
                <Button type="button" variant="primary" onClick={onGuest}>Continue as guest</Button>
            </div>
            <div className="max-w-prose space-y-4 border-t border-line pt-6">
                <p>With an account you collect points, and can use your credit and the offers for your account.</p>
                <div className="flex flex-wrap gap-3">
                    <ButtonLink to="/sign-in" state={origin}>Sign in to your account</ButtonLink>
                    <ButtonLink to="/register" state={origin}>Create an account</ButtonLink>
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
            <form onSubmit={onSubmit} className="max-w-2xl">
                <div className="grid gap-5 sm:grid-cols-2">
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
                <Button variant="primary" className="mt-8">Continue</Button>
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
            <TwoColumns>
                <div className="space-y-6">
                    <ul className="divide-y divide-line border-y border-line font-semibold">
                        {cart.lines.map(line => <li key={line.productId} className="py-2 wrap-break-word">{`${line.quantity} × ${line.title}`}</li>)}
                    </ul>
                    <p><TextLink to="/cart">Change products or codes</TextLink></p>
                    <div className="grid gap-6 sm:grid-cols-2">
                        <div className="min-w-0">
                            <address className="mb-2 wrap-anywhere not-italic">{address.map((line, i) => <div key={i}>{line}</div>)}</address>
                            <TextLink to="?step=address">Change address</TextLink>
                        </div>
                        <div>
                            <p>{`${deliveries[cart.deliveryMethod]} delivery`}</p>
                            <p className="mb-2">{payments[cart.payment]}</p>
                            <TextLink to="?step=delivery">Change delivery or payment</TextLink>
                        </div>
                    </div>
                </div>
                <div className="space-y-6"><CartTotals cart={cart} />{children}</div>
            </TwoColumns>
        </Section>
    );
}

/** What was chosen, and beside it the total with the way forward. */
function TwoColumns({ children }: { children: ReactNode }) {
    return <div className="grid items-start gap-x-14 gap-y-8 lg:grid-cols-[1fr_22rem] lg:[&>:last-child]:bg-surface lg:[&>:last-child]:p-6">{children}</div>;
}

export function OrderPlacedPage() {
    const id = (useLocation().state as { id?: number } | null)?.id;
    if (!id) return <Navigate to="/" replace />;
    return (
        <>
            <title>Order placed - Asp Core E-shop</title>
            <PageHeader title="Thank you!" />
            <p className="mb-8 font-display text-heading font-bold">{`Your order number is ${id}.`}</p>
            <ButtonLink to="/" variant="primary">Continue shopping</ButtonLink>
        </>
    );
}
