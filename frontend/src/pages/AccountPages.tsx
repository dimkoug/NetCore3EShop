import { useState, type FormEvent } from "react";
import { Link, Navigate, useLocation } from "react-router";
import { ApiError, request } from "../api";
import { Field, FormError } from "../components/Form";
import { PasswordStrength } from "../components/PasswordStrength";
import { messageOf, useShop } from "../shop";

/** Set by the page that needed the visitor to sign in. */
interface Origin { from?: string; expired?: boolean }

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
            <FormError message={form.error} />
            <Field label="Email" name="email" type="email" autoComplete="username" value={form.email} onChange={e => form.setEmail(e.target.value)} />
            <Field label="Password" name="password" type="password" autoComplete="current-password" value={form.password} onChange={e => form.setPassword(e.target.value)} />
            <button className="button-primary w-full" disabled={form.busy}>Sign in</button>
            <p>New here? <Link to="/register" state={origin} className="text-link">Create an account</Link></p>
        </form>
    );
}

export function RegisterPage() {
    const { session, signIn } = useShop();
    const origin = useLocation().state as Origin | null;
    const form = useAccountForm(async (email, password) => {
        await request("/auth/register", { method: "POST", body: { email, password } });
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
            <button className="button-primary w-full" disabled={form.busy}>Create account</button>
            <p>Already a customer? <Link to="/sign-in" state={origin} className="text-link">Sign in</Link></p>
        </form>
    );
}
