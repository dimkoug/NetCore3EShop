import { useState, type FormEvent } from "react";
import { ApiError } from "../api";
import { messageOf, useShop } from "../shop";
import { Button } from "../ui/Button";
import { Field, FormError } from "../ui/Field";

/** Email, password and what sending them needs. `submit` answers "more" if the form goes on; otherwise it stays locked until its page is gone. */
export function useAccountForm(submit: (email: string, password: string) => Promise<void | "more">) {
    const [email, setEmail] = useState("");
    const [password, setPassword] = useState("");
    const [error, setError] = useState("");
    const [busy, setBusy] = useState(false);

    async function onSubmit(event: FormEvent) {
        event.preventDefault();
        setBusy(true);
        setError("");
        try {
            if (await submit(email.trim(), password) === "more") setBusy(false);
        } catch (e) {
            setError(messageOf(e));
            setBusy(false);
        }
    }
    return { email, setEmail, password, setPassword, error, busy, onSubmit };
}

/** Asks for the code of a two-step sign-in only when it is needed. With `account` only that one can sign in. */
export function SignInForm({ account }: { account?: string }) {
    const { signIn } = useShop();
    const [step, setStep] = useState<"password" | "code" | "recovery">("password");
    const [code, setCode] = useState("");
    const form = useAccountForm(async (email, password) => {
        try {
            await signIn(account ?? email, password, step === "code" ? { code } : step === "recovery" ? { recoveryCode: code } : {});
        } catch (e) {
            if (!(e instanceof ApiError && e.status === 401)) throw e;
            if (e.reason === "code-required") {
                askFor("code");
                return "more";
            }
            if (e.reason === "code-wrong") throw e;
            askFor("password");
            throw new ApiError(401, account ? "This password is wrong." : "Email or password is wrong.");
        }
    });

    function askFor(next: typeof step) {
        setCode("");
        setStep(next);
    }

    return (
        <form onSubmit={form.onSubmit} className="space-y-4">
            <FormError message={form.error} />
            {step === "password" && <>
                {account
                    ? <p>Sign in as <strong className="wrap-anywhere">{account}</strong></p>
                    : <Field label="Email" name="email" type="email" autoComplete="username" value={form.email} onChange={e => form.setEmail(e.target.value)} />}
                <Field label="Password" name="password" type="password" autoComplete="current-password" data-autofocus={account && true} value={form.password} onChange={e => form.setPassword(e.target.value)} />
            </>}
            {step === "code" && (
                <Field key="code" label="Code from your authenticator app" name="code" inputMode="numeric" autoComplete="one-time-code" autoFocus value={code} onChange={e => setCode(e.target.value)} />
            )}
            {step === "recovery" && (
                <Field key="recovery" label="Recovery code" name="recoveryCode" autoComplete="off" autoFocus help="Each of them works once." value={code} onChange={e => setCode(e.target.value)} />
            )}
            <Button variant="primary" className="w-full" busy={form.busy}>Sign in</Button>
            {step === "code" && <Button type="button" variant="quiet" onClick={() => askFor("recovery")}>Use a recovery code</Button>}
            {step === "recovery" && <Button type="button" variant="quiet" onClick={() => askFor("code")}>Use the authenticator app</Button>}
        </form>
    );
}
