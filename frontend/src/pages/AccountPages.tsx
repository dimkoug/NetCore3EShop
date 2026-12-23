import { useState, type FormEvent } from "react";
import { Navigate, useLocation, useNavigate, useSearchParams } from "react-router";
import { ApiError, money, request, useApi, type Account as AccountData, type SavedAddress, type Token } from "../api";
import { Balance } from "../components/Balance";
import { day } from "../components/dates";
import { LoadError } from "../components/LoadError";
import { Page } from "../components/Page";
import { PasswordStrength } from "../components/PasswordStrength";
import { SignInForm, useAccountForm } from "../components/SignInForm";
import { useSending } from "../components/useSending";
import { isOwner, messageOf, useAccount, useShop } from "../shop";
import { Button, ButtonLink, TextLink } from "../ui/Button";
import { Choice, Field, FormError } from "../ui/Field";
import { PageHeader } from "../ui/PageHeader";
import { Panel } from "../ui/Panel";

/** Set by the page that needed the visitor to sign in. */
interface Origin { from?: string; expired?: boolean; newPassword?: boolean; deleted?: boolean }

/** Below the form of somebody without an account yet: the reason to have one. */
function Benefits() {
    return <p className="mt-6 border-t border-line pt-5 text-muted">With an account you collect points, and can use your credit and the offers for your account.</p>;
}

export function SignInPage() {
    const { session } = useShop();
    const origin = useLocation().state as Origin | null;

    if (session) return <Navigate to={origin?.from ?? "/"} replace />;
    return (
        <Page narrow>
            <div className="space-y-4">
                <title>Sign in - Asp Core E-shop</title>
                <PageHeader title="Sign in" />
                {origin?.expired && <p>Please sign in again to continue.</p>}
                {origin?.newPassword && <p role="status">Your password is changed. Sign in with the new one.</p>}
                {origin?.deleted && <p role="status">Your account is deleted.</p>}
                <SignInForm />
                <p><TextLink to="/forgot-password">Forgot your password?</TextLink></p>
                <p>New here? <TextLink to="/register" state={origin}>Create an account</TextLink></p>
            </div>
            <Benefits />
        </Page>
    );
}

export function RegisterPage() {
    const { session, signIn } = useShop();
    const origin = useLocation().state as Origin | null;
    const [referralCode, setReferralCode] = useState(useSearchParams()[0].get("referralCode") ?? "");
    const [birthday, setBirthday] = useState("");
    const [wantsNews, setWantsNews] = useState(false);
    const form = useAccountForm(async (email, password) => {
        await request("/auth/register", {
            method: "POST", body: { email, password, birthday: birthday || null, referralCode: referralCode.trim() || null, wantsNews },
        });
        await signIn(email, password);
    });

    if (session) return <Navigate to={origin?.from ?? "/"} replace />;
    return (
        <Page narrow>
            <form onSubmit={form.onSubmit} className="space-y-4">
                <title>Create an account - Asp Core E-shop</title>
                <PageHeader title="Create an account" />
                <FormError message={form.error} />
                <Field label="Email" name="email" type="email" autoComplete="username" value={form.email} onChange={e => form.setEmail(e.target.value)} />
                <Field label="Password" name="password" type="password" autoComplete="new-password" maxLength={100} value={form.password} onChange={e => form.setPassword(e.target.value)} />
                <PasswordStrength password={form.password} email={form.email} />
                <Field label="Birthday" name="birthday" type="date" autoComplete="bday" optional value={birthday} onChange={e => setBirthday(e.target.value)} />
                <Field label="Referral code of a friend" name="referralCode" autoComplete="off" optional value={referralCode} onChange={e => setReferralCode(e.target.value)} />
                <NewsChoice checked={wantsNews} onChange={setWantsNews} />
                <Button variant="primary" className="w-full" busy={form.busy}>Create account</Button>
                <p>Already a customer? <TextLink to="/sign-in" state={origin}>Sign in</TextLink></p>
            </form>
            <Benefits />
        </Page>
    );
}

/** Off until the customer wants them. */
function NewsChoice({ checked, busy, onChange }: { checked: boolean; busy?: boolean; onChange: (wanted: boolean) => void }) {
    return <Choice type="checkbox" checked={checked} disabled={busy} onChange={e => onChange(e.target.checked)}
        help="About vouchers, your birthday and products left in your cart. You can stop them at any time.">Send me emails about offers</Choice>;
}

/** The link in every such email leads here. It asks first, because some mail programs open links by themselves. */
export function UnsubscribePage() {
    const key = new URLSearchParams(useLocation().hash.slice(1)).get("key");
    const [done, setDone] = useState(false);
    const { busy, message, submit } = useSending();
    return (
        <Page narrow>
            <title>Emails about offers - Asp Core E-shop</title>
            <PageHeader title="Emails about offers" />
            {!key ? <p>This link is not complete. <TextLink to="/account">Go to your account</TextLink></p>
                : done ? <p role="status">You get no more emails about offers. We still write to you about your orders.</p> : (
                    <form className="space-y-4" onSubmit={submit(async () => {
                        await request("/account/news/stop", { method: "POST", body: { key } });
                        setDone(true);
                    })}>
                        <p>Do you want no more emails about offers, vouchers and your cart?</p>
                        <FormError message={message()} />
                        <Button variant="primary" className="w-full" busy={busy}>Stop these emails</Button>
                    </form>
                )}
        </Page>
    );
}

export function ForgotPasswordPage() {
    const [sentTo, setSentTo] = useState("");
    const form = useAccountForm(async email => {
        await request("/auth/forgot-password", { method: "POST", body: { email } });
        setSentTo(email);
    });

    return (
        <Page narrow>
            <form onSubmit={form.onSubmit} className="space-y-4">
                <title>Choose a new password - Asp Core E-shop</title>
                <PageHeader title="Choose a new password" />
                {sentTo ? <p role="status">{`If ${sentTo} has an account, we have sent a link to it. It works for one day.`}</p> : <>
                    <p>We will email you a link.</p>
                    <FormError message={form.error} />
                    <Field label="Email" name="email" type="email" autoComplete="username" value={form.email} onChange={e => form.setEmail(e.target.value)} />
                    <Button variant="primary" className="w-full" busy={form.busy}>Send link</Button>
                </>}
            </form>
        </Page>
    );
}

/** The link in the email leads here. */
export function ResetPasswordPage() {
    const navigate = useNavigate();
    const link = new URLSearchParams(useLocation().hash.slice(1));
    const email = link.get("email") ?? "", code = link.get("code");
    const form = useAccountForm(async (_, password) => {
        await request("/auth/reset-password", { method: "POST", body: { email, code, password } });
        await navigate("/sign-in", { replace: true, state: { newPassword: true } });
    });

    if (!email || !code) return (
        <Page narrow>
            <title>Choose a new password - Asp Core E-shop</title>
            <PageHeader title="Choose a new password" />
            <p>This link is not complete. <TextLink to="/forgot-password">Ask for a new one</TextLink></p>
        </Page>
    );
    return (
        <Page narrow>
            <form onSubmit={form.onSubmit} className="space-y-4">
                <title>Choose a new password - Asp Core E-shop</title>
                <PageHeader title="Choose a new password" />
                <FormError message={form.error} />
                <Field label="New password" name="password" type="password" autoComplete="new-password" maxLength={100} value={form.password} onChange={e => form.setPassword(e.target.value)} />
                <PasswordStrength password={form.password} email={email} />
                <Button variant="primary" className="w-full" busy={form.busy}>Save password</Button>
            </form>
        </Page>
    );
}

/** Points, credit and other benefits. */
export function AccountPage() {
    const { token } = useShop();
    return token ? <Account token={token} /> : <Navigate to="/sign-in" replace state={{ from: "/account" }} />;
}

function Account({ token }: { token: Token }) {
    const { session, expire, signOut } = useShop();
    const { data, error, expired, retry } = useAccount(token);
    const [changed, setChanged] = useState<AccountData>();
    const [message, setMessage] = useState("");
    const news = useSending();

    if (error) return expired ? null : <LoadError retry={retry} />;
    const account = changed ?? data;
    if (!account) return null;

    async function saveBirthday(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const birthday = new FormData(event.currentTarget).get("birthday");
        try {
            setChanged(await request<AccountData>("/account/birthday", { method: "PUT", token, body: { birthday } }));
        } catch (e) {
            if (e instanceof ApiError && e.status === 401) expire();
            else setMessage(messageOf(e));
        }
    }

    const facts: [string, string][] = [];
    if (account.groups.length) facts.push(["Member of", account.groups.join(", ")]);
    facts.push(["Referral code", account.referralCode]);
    if (account.birthday) facts.push(["Birthday", day(account.birthday)]);
    return (
        <Page>
            <title>Points and benefits - Asp Core E-shop</title>
            <PageHeader title="Points and benefits" actions={<><ButtonLink to="/account/orders">Your orders</ButtonLink><ButtonLink to="/account/wishes">Wish list</ButtonLink><ButtonLink to="/account/security">Sign-in and security</ButtonLink></>} />
            <div className="grid items-start gap-2.5 sm:gap-4.5 md:grid-cols-2">
                <Panel title="What you can spend">
                    <dl className="grid grid-cols-2 gap-3">
                        <Balance name="Points">{account.points}</Balance>
                        <Balance name="Credit">{money(account.credit)}</Balance>
                    </dl>
                    <p className="mt-4">You get 1 point for every euro you spend on products. Use points and credit in your cart.</p>
                </Panel>
                <Panel title="About you">
                    <dl className="divide-y divide-line">
                        {facts.map(([name, value]) => (
                            <div key={name} className="flex items-baseline justify-between gap-6 py-2.5 first:pt-0">
                                <dt className="text-muted">{name}</dt><dd className="min-w-0 text-right font-semibold wrap-break-word tabular-nums">{value}</dd>
                            </div>
                        ))}
                    </dl>
                    <p className="border-t border-line pt-3">Friends can enter your referral code when they register, or
                        open <TextLink reloadDocument to={`/register?referralCode=${account.referralCode}`}>your personal link</TextLink>.</p>
                </Panel>
                {!account.birthday && (
                    <Panel title="Offers for your birthday">
                        <form onSubmit={saveBirthday} className="max-w-sm space-y-3">
                            <FormError message={message} />
                            <Field label="Birthday" name="birthday" type="date" autoComplete="bday" help="We use it for birthday offers. You can enter it only once." />
                            <Button>Save birthday</Button>
                        </form>
                    </Panel>
                )}
                <Panel title="Emails">
                    <FormError message={news.message()} />
                    <NewsChoice checked={account.wantsNews} busy={news.busy} onChange={wanted => news.send(async () =>
                        setChanged(await request<AccountData>("/account/news", { method: "PUT", token, body: { wanted } })))} />
                    {account.wantsNews && <p className="mt-2 text-muted">They only go to an address that you have confirmed. See <TextLink to="/account/security">Sign-in and security</TextLink>.</p>}
                </Panel>
            </div>
            <Addresses token={token} />
            {/* On a phone the header has no room for these. */}
            <div className="mt-4 space-y-3 sm:hidden">
                {isOwner(session) && <ButtonLink to="/manage" className="w-full">Manage shop</ButtonLink>}
                <Button type="button" className="w-full" onClick={signOut}>Sign out</Button>
            </div>
        </Page>
    );
}

/** Kept at checkout, which is also the way to add one. */
function Addresses({ token }: { token: Token }) {
    const { data, retry } = useApi<SavedAddress[]>("/account/addresses", token);
    const { busy, message, send } = useSending();
    if (!data?.length) return null;
    return (
        <Panel title="Saved addresses" className="mt-2.5 sm:mt-4.5">
            <FormError message={message()} />
            <ul className="divide-y divide-line">
                {data.map(a => (
                    <li key={a.id} className="flex items-center justify-between gap-4 py-2">
                        <span className="min-w-0 wrap-anywhere">
                            {[`${a.firstName} ${a.lastName}`, a.addressLine1, a.addressLine2, `${a.zipCode} ${a.city}`, a.state, a.country].filter(Boolean).join(", ")}
                        </span>
                        <Button type="button" variant="quiet" aria-label={`Delete ${a.addressLine1}`} busy={busy}
                            onClick={() => send(async () => { await request(`/account/addresses/${a.id}`, { method: "DELETE", token }); retry(); })}>Delete</Button>
                    </li>
                ))}
            </ul>
        </Panel>
    );
}
