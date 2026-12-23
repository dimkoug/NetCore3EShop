import { QRCodeSVG } from "qrcode.react";
import { useEffect, useRef, useState } from "react";
import { Navigate, useLocation } from "react-router";
import { request, useApi, type Security, type Token } from "../api";
import { LoadError } from "../components/LoadError";
import { Page } from "../components/Page";
import { PasswordStrength } from "../components/PasswordStrength";
import { useSending } from "../components/useSending";
import { useShop, type Tokens } from "../shop";
import { Badge } from "../ui/Badge";
import { Button, TextLink } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { Field, FormError } from "../ui/Field";
import { PageHeader } from "../ui/PageHeader";
import { Panel } from "../ui/Panel";

const address = "/account/security";

/** How the customer gets into the account, and what the shop keeps about it. */
export function SecurityPage() {
    const { session, token, forget } = useShop();
    const [before] = useState(session);
    const [deleted, setDeleted] = useState(false);
    if (!session || !token) return <Navigate to="/sign-in" replace state={deleted ? { deleted } : { from: address, expired: before !== null }} />;
    return (
        <Page>
            <title>Sign-in and security - Asp Core E-shop</title>
            <PageHeader title="Sign-in and security" />
            <div className="grid items-start gap-2.5 sm:gap-4.5 md:grid-cols-2">
                <PasswordPanel token={token} email={session.email} />
                <EmailPanel token={token} email={session.email} />
                <TwoStepPanel token={token} />
                <DataPanel token={token} onDeleted={() => { setDeleted(true); forget(); }} />
            </div>
        </Page>
    );
}

/** Always on the page: screen readers only announce changes inside an existing element. */
const Done = ({ children }: { children: string }) =>
    <p role="status" className={children ? "mb-4 rounded-md bg-good/15 px-4 py-2.5 font-semibold wrap-anywhere text-good" : ""}>{children}</p>;

function PasswordPanel({ token, email }: { token: Token; email: string }) {
    const { renewSession } = useShop();
    const [current, setCurrent] = useState("");
    const [next, setNext] = useState("");
    const [done, setDone] = useState("");
    const { busy, fields, message, submit } = useSending();

    const save = submit(async () => {
        setDone("");
        renewSession(await request<Tokens>(`${address}/password`, { method: "PUT", token, body: { currentPassword: current, newPassword: next } }));
        setCurrent("");
        setNext("");
        setDone("Your password is changed. All other devices are signed out.");
    });
    return (
        <Panel title="Password">
            <Done>{done}</Done>
            <form onSubmit={save} className="space-y-4">
                <FormError message={message("newPassword")} />
                <Field label="Current password" type="password" autoComplete="current-password" value={current} onChange={e => setCurrent(e.target.value)} />
                <Field label="New password" type="password" autoComplete="new-password" maxLength={100} error={fields.newPassword} value={next} onChange={e => setNext(e.target.value)} />
                <PasswordStrength password={next} email={email} />
                <Button variant="primary" busy={busy}>Save password</Button>
            </form>
        </Panel>
    );
}

function EmailPanel({ token, email }: { token: Token; email: string }) {
    const [next, setNext] = useState("");
    const [password, setPassword] = useState("");
    const [done, setDone] = useState("");
    const { busy, fields, message, send, submit } = useSending();
    const { data } = useApi<Security>(address, token);

    const confirm = () => send(async () => {
        setDone("");
        await request(`${address}/email/confirmation`, { method: "POST", token });
        setDone(`We have sent the link to ${email}.`);
    });
    const save = submit(async () => {
        setDone("");
        const newEmail = next.trim();
        await request(`${address}/email`, { method: "POST", token, body: { newEmail, password } });
        setNext("");
        setPassword("");
        setDone(`We have sent a link to ${newEmail}. Your address changes when you open it.`);
    });
    return (
        <Panel title="Email address" actions={data && <Badge tone={data.emailConfirmed ? "good" : "warning"}>{data.emailConfirmed ? "Confirmed" : "Not confirmed"}</Badge>}>
            <Done>{done}</Done>
            <p className="mb-4">You sign in with <strong className="wrap-anywhere">{email}</strong>.</p>
            {data?.emailConfirmed === false && (
                <div className="mb-6 space-y-3">
                    <p>Open the link in the email that we sent you when you registered.</p>
                    <Button type="button" busy={busy} onClick={confirm}>Send the link again</Button>
                </div>
            )}
            <form onSubmit={save} className="space-y-4">
                <FormError message={message("newEmail")} />
                <Field label="New email address" type="email" autoComplete="email" maxLength={256} error={fields.newEmail} value={next} onChange={e => setNext(e.target.value)} />
                <Field label="Password" type="password" autoComplete="current-password" value={password} onChange={e => setPassword(e.target.value)} />
                <Button variant="primary" busy={busy}>Send link</Button>
            </form>
        </Panel>
    );
}

interface AuthenticatorKey { sharedKey: string; uri: string }

/** The codes stay here and not further below: they are shown only once, and turning it on renews everything else. */
function TwoStepPanel({ token }: { token: Token }) {
    const { data, error, retry } = useApi<Security>(address, token);
    const { expire } = useShop();
    const [codes, setCodes] = useState<string[]>();
    const expired = error?.status === 401;
    useEffect(() => {
        if (expired) expire();
    }, [expired, expire]);

    const saved = () => {
        setCodes(undefined);
        retry();
    };
    return (
        <Panel title="Two-step sign-in" actions={data && !codes && <Badge tone={data.twoFactor ? "good" : "neutral"}>{data.twoFactor ? "On" : "Off"}</Badge>}>
            {codes ? <RecoveryCodes codes={codes} onSaved={saved} />
                : error ? !expired && <LoadError retry={retry} />
                : data && (data.twoFactor ? <TurnOff token={token} left={data.recoveryCodesLeft} onCodes={setCodes} /> : <TurnOn token={token} onCodes={setCodes} />)}
        </Panel>
    );
}

function TurnOn({ token, onCodes }: { token: Token; onCodes: (codes: string[]) => void }) {
    const { renewSession } = useShop();
    const [password, setPassword] = useState("");
    const [key, setKey] = useState<AuthenticatorKey>();
    const [code, setCode] = useState("");
    const { busy, message, submit } = useSending();

    if (!key) return (
        <form className="space-y-4" onSubmit={submit(async () =>
            setKey(await request<AuthenticatorKey>(`${address}/authenticator`, { method: "POST", token, body: { password } })))}>
            <p>After your password, the shop asks for a code from an app on your phone. A stolen password is then not enough.</p>
            <FormError message={message()} />
            <Field label="Password" type="password" autoComplete="current-password" value={password} onChange={e => setPassword(e.target.value)} />
            <Button variant="primary" busy={busy}>Set up</Button>
        </form>
    );
    return (
        <form className="space-y-4" onSubmit={submit(async () => {
            const { recoveryCodes, ...tokens } = await request<Tokens & { recoveryCodes: string[] }>(`${address}/two-factor`, { method: "POST", token, body: { code, password } });
            onCodes(recoveryCodes);
            renewSession(tokens);
        })}>
            <p>Scan this picture with an authenticator app, such as Google Authenticator or Microsoft Authenticator.</p>
            {/* Phones read dark on light best, so it stays that way in the dark. */}
            <QRCodeSVG value={key.uri} size={200} marginSize={4} role="img" aria-label="QR code for your authenticator app" className="max-w-full rounded-md" />
            <p>Or type this key into the app: <strong className="font-mono wrap-anywhere">{key.sharedKey}</strong></p>
            <FormError message={message()} />
            <Field label="Code from the app" inputMode="numeric" autoComplete="one-time-code" autoFocus value={code} onChange={e => setCode(e.target.value)} />
            <Button variant="primary" busy={busy}>Turn on</Button>
        </form>
    );
}

function TurnOff({ token, left, onCodes }: { token: Token; left: number; onCodes: (codes: string[]) => void }) {
    const { renewSession } = useShop();
    const [password, setPassword] = useState("");
    const { busy, message, submit, send } = useSending();
    const form = useRef<HTMLFormElement>(null);

    const newCodes = submit(async () =>
        onCodes((await request<{ recoveryCodes: string[] }>(`${address}/recovery-codes`, { method: "POST", token, body: { password } })).recoveryCodes));
    const turnOff = () => {
        // This button does not submit the form, so the browser would not ask for the password.
        if (form.current!.reportValidity()) void send(async () =>
            renewSession(await request<Tokens>(`${address}/two-factor`, { method: "DELETE", token, body: { password } })));
    };
    return (
        <form ref={form} onSubmit={newCodes} className="space-y-4">
            <p>When you sign in, the shop asks for a code from your authenticator app. Without your phone, a recovery code lets you in.</p>
            <p className={left < 3 ? "font-semibold text-warning" : ""}>{`${left} recovery ${left === 1 ? "code" : "codes"} left`}</p>
            <FormError message={message()} />
            <Field label="Password" type="password" autoComplete="current-password" value={password} onChange={e => setPassword(e.target.value)} />
            <div className="flex flex-wrap gap-3">
                <Button busy={busy}>New recovery codes</Button>
                <Button type="button" busy={busy} onClick={turnOff}>Turn off</Button>
            </div>
        </form>
    );
}

function RecoveryCodes({ codes, onSaved }: { codes: string[]; onSaved: () => void }) {
    const [copied, setCopied] = useState("");
    const text = useRef<HTMLParagraphElement>(null);
    // The button that was pressed is gone, and the keyboard would start again at the top of the page.
    useEffect(() => text.current?.focus(), []);

    // Browsers only offer the clipboard to pages with HTTPS or on this computer.
    const copy = async () => {
        try {
            await navigator.clipboard.writeText(codes.join("\n"));
            setCopied("Copied.");
        } catch {
            setCopied("Copying did not work. Select the codes and copy them yourself.");
        }
    };
    return (
        <div className="space-y-4">
            <p ref={text} tabIndex={-1}><strong>Save these recovery codes now. They are not shown again.</strong> If you lose your phone, each of them lets you in once. Earlier ones no longer work.</p>
            <ul className="grid grid-cols-2 gap-x-6 gap-y-1 rounded-md bg-quiet px-4 py-3 font-mono">{codes.map(code => <li key={code} className="wrap-anywhere">{code}</li>)}</ul>
            <div className="flex flex-wrap gap-3">
                <Button type="button" variant="primary" onClick={copy}>Copy codes</Button>
                <Button type="button" onClick={onSaved}>I have saved them</Button>
            </div>
            <p role="status">{copied}</p>
        </div>
    );
}

function DataPanel({ token, onDeleted }: { token: Token; onDeleted: () => void }) {
    const [deleting, setDeleting] = useState(false);
    const { busy, message, send } = useSending();

    const download = () => send(async () => {
        const data = await request<Record<string, string>>(`${address}/personal-data`, { token });
        const file = URL.createObjectURL(new Blob([JSON.stringify(data, null, 2)], { type: "application/json" }));
        const link = document.createElement("a");
        link.href = file;
        link.download = "personal-data.json";
        link.click();
        // Some browsers only start to read the file after this.
        setTimeout(() => URL.revokeObjectURL(file));
    });
    return (
        <Panel title="Your data">
            <FormError message={message()} />
            <p className="mb-3">A file with what your account holds about you.</p>
            <Button type="button" busy={busy} onClick={download}>Download your data</Button>
            <p className="mt-5 mb-3 border-t border-line pt-4">Deleting your account also deletes your points, credit and saved cart. The shop keeps your orders.</p>
            <Button type="button" onClick={() => setDeleting(true)}>Delete account</Button>
            {deleting && <DeleteAccount token={token} onClose={() => setDeleting(false)} onDeleted={onDeleted} />}
        </Panel>
    );
}

function DeleteAccount({ token, onClose, onDeleted }: { token: Token; onClose: () => void; onDeleted: () => void }) {
    const [password, setPassword] = useState("");
    const { busy, message, submit } = useSending();
    return (
        <Dialog title="Delete your account?" onClose={onClose} busy={busy}>
            <form className="space-y-4" onSubmit={submit(async () => {
                await request(address, { method: "DELETE", token, body: { password } });
                onDeleted();
            })}>
                <p>This cannot be undone.</p>
                <FormError message={message()} />
                <Field label="Password" type="password" autoComplete="current-password" data-autofocus value={password} onChange={e => setPassword(e.target.value)} />
                <Button variant="danger" busy={busy}>Delete account</Button>
            </form>
        </Dialog>
    );
}

/** The link in the email leads here. It asks first, because some mail programs open links by themselves. */
export function ConfirmEmailPage() {
    const { session, expire } = useShop();
    const link = new URLSearchParams(useLocation().hash.slice(1));
    const [userId, email, code] = ["userId", "email", "code"].map(name => link.get(name));
    const [done, setDone] = useState(false);
    const { busy, message, submit } = useSending();
    const isNew = link.has("welcome");
    const title = isNew ? "Confirm your email address" : "New email address";

    return (
        <Page narrow>
            <title>{`${title} - Asp Core E-shop`}</title>
            <PageHeader title={title} />
            {!userId || !email || !code ? <p>This link is not complete. <TextLink to={address}>Ask for a new one</TextLink></p>
                : done && isNew ? <>
                    <p role="status" className="mb-4">Your email address is confirmed.</p>
                    <p><TextLink to="/">Go to the shop</TextLink></p>
                </>
                : done ? <>
                    <p role="status" className="mb-4 wrap-anywhere">{`Your email address is changed. Sign in with ${email} from now on.`}</p>
                    <p><TextLink to="/sign-in">Sign in</TextLink></p>
                </> : (
                    <form className="space-y-4" onSubmit={submit(async () => {
                        await request(`${address}/email/confirm`, { method: "POST", body: { userId, email, code } });
                        setDone(true);
                        // The change ended all sign-ins, this one too.
                        if (session && !isNew) expire();
                    })}>
                        {isNew ? <p>Is <strong className="wrap-anywhere">{email}</strong> your email address?</p>
                            : <p>From now on you sign in with <strong className="wrap-anywhere">{email}</strong>, and we send all emails there.</p>}
                        <FormError message={message()} />
                        <Button variant="primary" className="w-full" busy={busy}>{isNew ? "Confirm" : "Use this address"}</Button>
                    </form>
                )}
        </Page>
    );
}
