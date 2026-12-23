import { useCallback, useEffect, useRef, useState, type FormEvent, type ReactNode } from "react";
import { Navigate, useLocation, useNavigate, useSearchParams } from "react-router";
import { ApiError, request, useLoaded, type Cart, type SavedAddress, type Token } from "../api";
import { DeliveryAndPayment, deliveryNames, payments } from "../components/CartOptions";
import { CartSummary } from "../components/CartSummary";
import { Page } from "../components/Page";
import { messageOf, useShop } from "../shop";
import { Button, ButtonLink, TextLink } from "../ui/Button";
import { Choice, Field, FormError } from "../ui/Field";
import { PageHeader } from "../ui/PageHeader";
import { Panel } from "../ui/Panel";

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
                "/orders", { method: "POST", token, body: { ...details, saveAddress: details?.saveAddress === "on", cartId: cart!.id, expectedTotal: cart!.total, expectedAmountDue: cart!.amountDue } });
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
        <Page>
            <title>Checkout - Asp Core E-shop</title>
            <PageHeader title="Checkout" />
            <Steps current={step} signedIn={!!session} />
            <div className="grid items-start gap-2.5 sm:gap-4.5 lg:grid-cols-[minmax(0,1fr)_24rem]">
                {step === "account" && <AccountStep onGuest={() => setGuest(true)} />}
                {step === "address" && (
                    <AddressStep token={token} email={session?.email ?? ""} typed={details} onDone={typed => {
                        setDetails(typed);
                        navigate("?step=delivery");
                    }} />
                )}
                {step === "delivery" && (
                    <Section title="Delivery and payment">
                        <DeliveryAndPayment cart={cart} />
                        <div className="flex flex-wrap gap-3 border-t border-line pt-5">
                            <Button type="button" variant="primary" onClick={() => navigate("?step=review")}>Continue</Button>
                            <ButtonLink to="?step=address">Back</ButtonLink>
                        </div>
                    </Section>
                )}
                {step === "review" && <ReviewStep cart={cart} details={details!} />}
                <CartSummary cart={cart}>
                    {step === "review" && <>
                        <FormError message={error} />
                        <Button type="button" variant="primary" className="w-full" busy={busy} onClick={placeOrder}>Place order</Button>
                    </>}
                </CartSummary>
            </div>
        </Page>
    );
}

function Steps({ current, signedIn }: { current: Step; signedIn: boolean }) {
    const steps = (Object.keys(titles) as Step[]).filter(step => step !== "account" || !signedIn);
    return (
        <ol aria-label="Checkout steps" className="mb-4 grid auto-cols-fr grid-flow-col gap-1.5">
            {steps.map((step, i) => (
                <li key={step} aria-current={step === current ? "step" : undefined}
                    className={`border-t-4 pt-2 [counter-increment:step] before:mr-1.5 before:content-[counter(step)] ${i > steps.indexOf(current) ? "border-control/40 text-muted" : "border-action"} ${step === current ? "font-bold" : ""}`}>{titles[step]}</li>
            ))}
        </ol>
    );
}

/** Moves the focus to its title, so that screen readers notice the new step. */
function Section({ title, children }: { title: string; children: ReactNode }) {
    const heading = useRef<HTMLHeadingElement>(null);
    useEffect(() => heading.current?.focus(), []);
    return (
        <Panel className="space-y-5 sm:p-6!">
            <h2 ref={heading} tabIndex={-1} className="outline-none">{title}</h2>
            {children}
        </Panel>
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
            <div className="max-w-prose space-y-4 border-t border-line pt-5">
                <p>With an account you collect points, and can use your credit and the offers for your account.</p>
                <div className="flex flex-wrap gap-3">
                    <ButtonLink to="/sign-in" state={origin}>Sign in to your account</ButtonLink>
                    <ButtonLink to="/register" state={origin}>Create an account</ButtonLink>
                </div>
            </div>
        </Section>
    );
}

/** The addresses that the customer kept. A guest has none, and without an answer the form is simply empty. */
function useSavedAddresses(token?: Token) {
    const { data, loading } = useLoaded(token ? "/account/addresses" : null,
        useCallback((signal: AbortSignal) => request<SavedAddress[]>("/account/addresses", { token, signal }), [token]));
    return { saved: data ?? [], loading };
}

interface AddressStepProps { token?: Token; email: string; typed?: Details; onDone: (typed: Details) => void }

function AddressStep({ token, email, typed, onDone }: AddressStepProps) {
    const { saved, loading } = useSavedAddresses(token);
    // Until the customer chooses: what was typed before going back, or else the last address.
    const [chosen, setChosen] = useState<string>();
    if (loading) return <Section title="Address">{null}</Section>;

    const id = chosen ?? (typed ? "" : String(saved[0]?.id ?? ""));
    const address = saved.find(a => String(a.id) === id);
    const details: Details = address
        ? Object.fromEntries(Object.entries(address).map(([name, value]) => [name, String(value ?? "")]))
        : chosen === undefined && typed ? typed : { email };
    return (
        <Section title="Address">
            {saved.length > 0 && (
                <Field as="select" label="Saved addresses" className="max-w-3xl" value={id} onChange={e => setChosen(e.target.value)}>
                    {saved.map(a => <option key={a.id} value={a.id}>{`${a.firstName} ${a.lastName}, ${a.addressLine1}, ${a.city}`}</option>)}
                    <option value="">Another address</option>
                </Field>
            )}
            {/* The key fills the fields again when another address is chosen. */}
            <AddressForm key={chosen ?? "first"} details={details} canSave={!!token} onDone={onDone} />
        </Section>
    );
}

function AddressForm({ details, canSave, onDone }: { details: Details; canSave: boolean; onDone: (typed: Details) => void }) {
    function onSubmit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        onDone(Object.fromEntries(new FormData(event.currentTarget)) as Details);
    }

    const field = (name: string) => ({ name, defaultValue: details[name] });
    return (
        <form onSubmit={onSubmit} className="max-w-3xl">
            <div className="grid gap-x-5 gap-y-4 sm:grid-cols-2">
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
            {canSave && <Choice type="checkbox" name="saveAddress" className="mt-3" defaultChecked={details.saveAddress === "on"}>Save this address for next time</Choice>}
            <Button variant="primary" className="mt-6">Continue</Button>
        </form>
    );
}

function ReviewStep({ cart, details }: { cart: Cart; details: Details }) {
    const address = [
        `${details.firstName} ${details.lastName}`, details.addressLine1, details.addressLine2, `${details.zipCode} ${details.city}`,
        details.state, details.country, details.email, details.phoneNumber,
    ].filter(Boolean);
    return (
        <Section title="Check your order">
            <div className="grid gap-x-8 gap-y-6 sm:grid-cols-2">
                <div className="min-w-0">
                    <h3 className="mb-1 font-semibold">Send to</h3>
                    <address className="mb-2 wrap-anywhere not-italic">{address.map((line, i) => <div key={i}>{line}</div>)}</address>
                    <TextLink alone to="?step=address">Change address</TextLink>
                </div>
                <div>
                    <h3 className="mb-1 font-semibold">Delivery and payment</h3>
                    <p>{deliveryNames[cart.deliveryMethod]}</p>
                    <p className="mb-2">{payments[cart.payment]}</p>
                    <TextLink alone to="?step=delivery">Change delivery or payment</TextLink>
                </div>
            </div>
            <p className="border-t border-line pt-5"><TextLink alone to="/cart">Change products or codes</TextLink></p>
        </Section>
    );
}

export function OrderPlacedPage() {
    const id = (useLocation().state as { id?: number } | null)?.id;
    if (!id) return <Navigate to="/" replace />;
    return (
        <Page narrow>
            <title>Order placed - Asp Core E-shop</title>
            <PageHeader title="Thank you!" />
            <p className="mb-1 text-heading font-bold">{`Your order number is ${id}.`}</p>
            <p className="mb-6">You will get an email with your order.</p>
            <ButtonLink to="/" variant="primary">Continue shopping</ButtonLink>
        </Page>
    );
}
