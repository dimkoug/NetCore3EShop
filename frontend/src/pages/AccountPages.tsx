import { useEffect, useState, type FormEvent } from "react";
import { Link, Navigate, useLocation, useNavigate, useSearchParams } from "react-router";
import { ApiError, money, request, useApi, type Account, type Token } from "../api";
import { Field, FormError } from "../components/Form";
import { LoadError } from "../components/LoadError";
import { PasswordStrength } from "../components/PasswordStrength";
import { messageOf, useShop } from "../shop";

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
        <form onSubmit={form.onSubmit} className="mx-auto max-w-sm space-y-4">
            <title>Sign in - Asp Core E-shop</title>
            <h1>Sign in</h1>
            {origin?.expired && <p>Please sign in again to continue.</p>}
            {origin?.newPassword && <p role="status">Your password is changed. Sign in with the new one.</p>}
            <FormError message={form.error} />
            <Field label="Email" name="email" type="email" autoComplete="username" value={form.email} onChange={e => form.setEmail(e.target.value)} />
            <Field label="Password" name="password" type="password" autoComplete="current-password" value={form.password} onChange={e => form.setPassword(e.target.value)} />
            <button className="button-primary w-full" disabled={form.busy}>Sign in</button>
            <p><Link to="/forgot-password" className="text-link">Forgot your password?</Link></p>
            <p>New here? <Link to="/register" state={origin} className="text-link">Create an account</Link></p>
        </form>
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
        <form onSubmit={form.onSubmit} className="mx-auto max-w-sm space-y-4">
            <title>Create an account - Asp Core E-shop</title>
            <h1>Create an account</h1>
            <FormError message={form.error} />
            <Field label="Email" name="email" type="email" autoComplete="username" value={form.email} onChange={e => form.setEmail(e.target.value)} />
            <Field label="Password" name="password" type="password" autoComplete="new-password" maxLength={100} value={form.password} onChange={e => form.setPassword(e.target.value)} />
            <PasswordStrength password={form.password} email={form.email} />
            <Field label="Birthday" name="birthday" type="date" autoComplete="bday" optional value={birthday} onChange={e => setBirthday(e.target.value)} />
            <Field label="Referral code of a friend" name="referralCode" autoComplete="off" optional value={referralCode} onChange={e => setReferralCode(e.target.value)} />
            <button className="button-primary w-full" disabled={form.busy}>Create account</button>
            <p>Already a customer? <Link to="/sign-in" state={origin} className="text-link">Sign in</Link></p>
        </form>
    );
}

export function ForgotPasswordPage() {
    const [sentTo, setSentTo] = useState("");
    const form = useAccountForm(async email => {
        await request("/auth/forgot-password", { method: "POST", body: { email } });
        setSentTo(email);
    });

    return (
        <form onSubmit={form.onSubmit} className="mx-auto max-w-sm space-y-4">
            <title>Choose a new password - Asp Core E-shop</title>
            <h1>Choose a new password</h1>
            {sentTo ? <p role="status">{`If ${sentTo} has an account, we have sent a link to it. It works for one day.`}</p> : <>
                <p>We will email you a link.</p>
                <FormError message={form.error} />
                <Field label="Email" name="email" type="email" autoComplete="username" value={form.email} onChange={e => form.setEmail(e.target.value)} />
                <button className="button-primary w-full" disabled={form.busy}>Send link</button>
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
        <p>This link is not complete. <Link to="/forgot-password" className="text-link">Ask for a new one</Link></p>
    );
    return (
        <form onSubmit={form.onSubmit} className="mx-auto max-w-sm space-y-4">
            <title>Choose a new password - Asp Core E-shop</title>
            <h1>Choose a new password</h1>
            <FormError message={form.error} />
            <Field label="New password" name="password" type="password" autoComplete="new-password" maxLength={100} value={form.password} onChange={e => form.setPassword(e.target.value)} />
            <PasswordStrength password={form.password} email={email} />
            <button className="button-primary w-full" disabled={form.busy}>Save password</button>
        </form>
    );
}

/** Points, credit and other benefits. */
export function AccountPage() {
    const { token } = useShop();
    return token ? <Benefits token={token} /> : <Navigate to="/sign-in" replace state={{ from: "/account" }} />;
}

function Benefits({ token }: { token: Token }) {
    const { signOut } = useShop();
    const { data, error, retry } = useApi<Account>("/account", token);
    const [changed, setChanged] = useState<Account>();
    const [message, setMessage] = useState("");
    const expired = error?.status === 401;
    useEffect(() => {
        if (expired) signOut();
    }, [expired, signOut]);

    if (error) return expired ? null : <LoadError retry={retry} />;
    const account = changed ?? data;
    if (!account) return null;

    async function saveBirthday(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const birthday = new FormData(event.currentTarget).get("birthday");
        try {
            setChanged(await request<Account>("/account/birthday", { method: "PUT", token, body: { birthday } }));
        } catch (e) {
            if (e instanceof ApiError && e.status === 401) signOut();
            else setMessage(messageOf(e));
        }
    }

    const facts: [string, string | number][] = [["Points", account.points], ["Credit", money(account.credit)]];
    if (account.groups.length) facts.push(["Member of", account.groups.join(", ")]);
    facts.push(["Referral code", account.referralCode]);
    if (account.birthday) facts.push(["Birthday", longDate.format(new Date(account.birthday))]);
    return (
        <div className="max-w-prose space-y-6">
            <title>Points and benefits - Asp Core E-shop</title>
            <h1>Points and benefits</h1>
            <dl className="grid grid-cols-[max-content_1fr] gap-x-6 gap-y-1">
                {facts.map(([name, value]) => (
                    <div key={name} className="contents"><dt className="text-muted">{name}</dt><dd className="font-medium">{value}</dd></div>
                ))}
            </dl>
            <p>You get 1 point for every euro you spend on products. Use points and credit in your cart.</p>
            <p>Friends can enter your referral code when they register, or
                open <a href={`/register?referralCode=${account.referralCode}`} className="text-link">your personal link</a>.</p>
            {!account.birthday && (
                <form onSubmit={saveBirthday} className="max-w-xs space-y-3">
                    <FormError message={message} />
                    <Field label="Birthday" name="birthday" type="date" autoComplete="bday" />
                    <p className="text-sm text-muted">We use it for birthday offers. You can enter it only once.</p>
                    <button className="button">Save birthday</button>
                </form>
            )}
        </div>
    );
}

// The server sends a date without a time, which counts as UTC.
const longDate = new Intl.DateTimeFormat("en-IE", { dateStyle: "long", timeZone: "UTC" });
