import { useEffect, useState, type FormEvent, type ReactNode } from "react";
import { Navigate, useLocation, useNavigate, useSearchParams } from "react-router";
import { ApiError, money, request, useApi, type Account, type Token } from "../api";
import { LoadError } from "../components/LoadError";
import { PasswordStrength } from "../components/PasswordStrength";
import { messageOf, useShop } from "../shop";
import { Button, TextLink } from "../ui/Button";
import { Field, FormError } from "../ui/Field";
import { PageHeader } from "../ui/PageHeader";

/** Set by the page that needed the visitor to sign in. */
interface Origin { from?: string; expired?: boolean; newPassword?: boolean }

function useAccountForm(submit: (email: string, password: string) => Promise<void>) {
    const [email, setEmail] = useState("");
    const [password, setPassword] = useState("");
    const [error, setError] = useState("");
    const [busy, setBusy] = useState(false);

    async function onSubmit(event: FormEvent) {
        event.preventDefault();
        setBusy(true);
        setError("");
        try {
            await submit(email.trim(), password);
        } catch (e) {
            setError(messageOf(e));
            setBusy(false);
        }
    }
    return { email, setEmail, password, setPassword, error, busy, onSubmit };
}

/** A form with the reason to have an account next to it, on the pink paper that stands for saving. */
function BesideBenefits({ children }: { children: ReactNode }) {
    return (
        <div className="grid items-start gap-x-14 gap-y-10 md:grid-cols-[minmax(0,28rem)_minmax(0,1fr)]">
            {children}
            <p className="torn bg-offer px-6 pt-6 font-display text-heading font-bold text-paper-ink sm:px-10 sm:pt-10 lg:text-5xl">
                <span className="block max-w-[22ch] pb-6 sm:pb-10">With an account you collect points, and can use your credit and the offers for your account.</span>
            </p>
        </div>
    );
}

export function SignInPage() {
    const { session, signIn } = useShop();
    const origin = useLocation().state as Origin | null;
    const form = useAccountForm(async (email, password) => {
        try {
            await signIn(email, password);
        } catch (e) {
            throw e instanceof ApiError && e.status === 401 ? new ApiError(401, "Email or password is wrong.") : e;
        }
    });

    if (session) return <Navigate to={origin?.from ?? "/"} replace />;
    return (
        <BesideBenefits>
            <form onSubmit={form.onSubmit} className="max-w-md space-y-5">
                <title>Sign in - Asp Core E-shop</title>
                <PageHeader title="Sign in" />
                {origin?.expired && <p>Please sign in again to continue.</p>}
                {origin?.newPassword && <p role="status">Your password is changed. Sign in with the new one.</p>}
                <FormError message={form.error} />
                <Field label="Email" name="email" type="email" autoComplete="username" value={form.email} onChange={e => form.setEmail(e.target.value)} />
                <Field label="Password" name="password" type="password" autoComplete="current-password" value={form.password} onChange={e => form.setPassword(e.target.value)} />
                <Button variant="primary" className="w-full" busy={form.busy}>Sign in</Button>
                <p><TextLink to="/forgot-password">Forgot your password?</TextLink></p>
                <p>New here? <TextLink to="/register" state={origin}>Create an account</TextLink></p>
            </form>
        </BesideBenefits>
    );
}

export function RegisterPage() {
    const { session, signIn } = useShop();
    const origin = useLocation().state as Origin | null;
    const [referralCode, setReferralCode] = useState(useSearchParams()[0].get("referralCode") ?? "");
    const [birthday, setBirthday] = useState("");
    const form = useAccountForm(async (email, password) => {
        await request("/auth/register", {
            method: "POST", body: { email, password, birthday: birthday || null, referralCode: referralCode.trim() || null },
        });
        await signIn(email, password);
    });

    if (session) return <Navigate to={origin?.from ?? "/"} replace />;
    return (
        <BesideBenefits>
            <form onSubmit={form.onSubmit} className="max-w-md space-y-5">
                <title>Create an account - Asp Core E-shop</title>
                <PageHeader title="Create an account" />
                <FormError message={form.error} />
                <Field label="Email" name="email" type="email" autoComplete="username" value={form.email} onChange={e => form.setEmail(e.target.value)} />
                <Field label="Password" name="password" type="password" autoComplete="new-password" maxLength={100} value={form.password} onChange={e => form.setPassword(e.target.value)} />
                <PasswordStrength password={form.password} email={form.email} />
                <Field label="Birthday" name="birthday" type="date" autoComplete="bday" optional value={birthday} onChange={e => setBirthday(e.target.value)} />
                <Field label="Referral code of a friend" name="referralCode" autoComplete="off" optional value={referralCode} onChange={e => setReferralCode(e.target.value)} />
                <Button variant="primary" className="w-full" busy={form.busy}>Create account</Button>
                <p>Already a customer? <TextLink to="/sign-in" state={origin}>Sign in</TextLink></p>
            </form>
        </BesideBenefits>
    );
}

export function ForgotPasswordPage() {
    const [sentTo, setSentTo] = useState("");
    const form = useAccountForm(async email => {
        await request("/auth/forgot-password", { method: "POST", body: { email } });
        setSentTo(email);
    });

    return (
        <form onSubmit={form.onSubmit} className="max-w-md space-y-5">
            <title>Choose a new password - Asp Core E-shop</title>
            <PageHeader title="Choose a new password" />
            {sentTo ? <p role="status">{`If ${sentTo} has an account, we have sent a link to it. It works for one day.`}</p> : <>
                <p>We will email you a link.</p>
                <FormError message={form.error} />
                <Field label="Email" name="email" type="email" autoComplete="username" value={form.email} onChange={e => form.setEmail(e.target.value)} />
                <Button variant="primary" className="w-full" busy={form.busy}>Send link</Button>
            </>}
        </form>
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
        <>
            <title>Choose a new password - Asp Core E-shop</title>
            <PageHeader title="Choose a new password" />
            <p className="text-lg">This link is not complete. <TextLink to="/forgot-password">Ask for a new one</TextLink></p>
        </>
    );
    return (
        <form onSubmit={form.onSubmit} className="max-w-md space-y-5">
            <title>Choose a new password - Asp Core E-shop</title>
            <PageHeader title="Choose a new password" />
            <FormError message={form.error} />
            <Field label="New password" name="password" type="password" autoComplete="new-password" maxLength={100} value={form.password} onChange={e => form.setPassword(e.target.value)} />
            <PasswordStrength password={form.password} email={email} />
            <Button variant="primary" className="w-full" busy={form.busy}>Save password</Button>
        </form>
    );
}

/** Points, credit and other benefits. */
export function AccountPage() {
    const { token } = useShop();
    return token ? <Benefits token={token} /> : <Navigate to="/sign-in" replace state={{ from: "/account" }} />;
}

function Benefits({ token }: { token: Token }) {
    const { expire } = useShop();
    const { data, error, retry } = useApi<Account>("/account", token);
    const [changed, setChanged] = useState<Account>();
    const [message, setMessage] = useState("");
    const expired = error?.status === 401;
    useEffect(() => {
        if (expired) expire();
    }, [expired, expire]);

    if (error) return expired ? null : <LoadError retry={retry} />;
    const account = changed ?? data;
    if (!account) return null;

    async function saveBirthday(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const birthday = new FormData(event.currentTarget).get("birthday");
        try {
            setChanged(await request<Account>("/account/birthday", { method: "PUT", token, body: { birthday } }));
        } catch (e) {
            if (e instanceof ApiError && e.status === 401) expire();
            else setMessage(messageOf(e));
        }
    }

    const facts: [string, string][] = [];
    if (account.groups.length) facts.push(["Member of", account.groups.join(", ")]);
    facts.push(["Referral code", account.referralCode]);
    if (account.birthday) facts.push(["Birthday", longDate.format(new Date(account.birthday))]);
    return (
        <div className="max-w-prose space-y-8">
            <title>Points and benefits - Asp Core E-shop</title>
            <PageHeader title="Points and benefits" />
            <dl className="torn grid grid-cols-2 gap-6 bg-offer px-6 pt-6 text-paper-ink sm:px-8 sm:pt-8">
                <Balance name="Points">{account.points}</Balance>
                <Balance name="Credit">{money(account.credit)}</Balance>
            </dl>
            <dl className="divide-y divide-line border-y border-line">
                {facts.map(([name, value]) => (
                    <div key={name} className="flex items-baseline justify-between gap-6 py-3">
                        <dt className="text-muted">{name}</dt><dd className="min-w-0 text-right text-lg font-bold wrap-break-word tabular-nums">{value}</dd>
                    </div>
                ))}
            </dl>
            <p>You get 1 point for every euro you spend on products. Use points and credit in your cart.</p>
            <p>Friends can enter your referral code when they register, or
                open <TextLink reloadDocument to={`/register?referralCode=${account.referralCode}`}>your personal link</TextLink>.</p>
            {!account.birthday && (
                <form onSubmit={saveBirthday} className="max-w-xs space-y-3">
                    <FormError message={message} />
                    <Field label="Birthday" name="birthday" type="date" autoComplete="bday" help="We use it for birthday offers. You can enter it only once." />
                    <Button>Save birthday</Button>
                </form>
            )}
        </div>
    );
}

/** What the customer can spend, so it is on the pink paper. */
function Balance({ name, children }: { name: string; children: ReactNode }) {
    return <div className="min-w-0 pb-6"><dt className="font-semibold">{name}</dt><dd className="mt-1 font-display text-price font-extrabold wrap-anywhere">{children}</dd></div>;
}

// The server sends a date without a time, which counts as UTC.
const longDate = new Intl.DateTimeFormat("en-IE", { dateStyle: "long", timeZone: "UTC" });
