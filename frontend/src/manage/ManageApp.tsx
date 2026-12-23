import { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState, type ComponentType, type ReactNode } from "react";
import { Link, Navigate, NavLink, Route, Routes, useBlocker, useLocation, useNavigationType, useParams } from "react-router";
import { ApiError, request, useApi, type Options, type Security, type Token } from "../api";
import { Page } from "../components/Page";
import { SignInForm } from "../components/SignInForm";
import { isOwner, useShop } from "../shop";
import { Button, ButtonLink, TextLink } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { MenuIcon } from "../ui/icons";
import { PageHeader } from "../ui/PageHeader";
import { Panel } from "../ui/Panel";
import { useMenu } from "../ui/useMenu";
import { Balance } from "./Balance";
import { CategoryTree } from "./CategoryTree";
import { EditPage, NewPage, type Extras, type Intro } from "./FormPage";
import { ListPage } from "./ListPage";
import { LiveOrders } from "./LiveOrders";
import { ManageContext } from "./manageApi";
import { OfferList, OfferTemplates, OfferToDo } from "./OfferTemplates";
import { OrderProducts, OrderSteps } from "./OrderParts";
import { ProductExtras } from "./ProductExtras";
import { ReviewText } from "./ReviewText";
import { groups, sections, type Section } from "./sections";
import { SpecialPrices } from "./SpecialPrices";
import { Vouchers } from "./Vouchers";

// What differs from the lists and forms that all sections share.
const lists: Record<string, ComponentType<{ section: Section }>> = { "shop-categories": CategoryTree, offers: OfferList };
const intros: Record<string, Intro> = { customers: Balance, offers: OfferToDo, orders: OrderSteps, reviews: ReviewText };
const extras: Record<string, Extras> = { products: ProductExtras, orders: OrderProducts, offers: props => <><SpecialPrices {...props} /><Vouchers {...props} /></> };

/** Looks once whether the API would refuse this owner. Later the area stays, with all that was typed, whatever happens to the sign-in. */
export default function ManageApp() {
    const { session, token } = useShop();
    const [open, setOpen] = useState(false);
    return open || !token || !session || !isOwner(session) ? <ManageArea /> : <TwoStepFirst token={token} onOpen={() => setOpen(true)} />;
}

function TwoStepFirst({ token, onOpen }: { token: Token; onOpen: () => void }) {
    const { data, error } = useApi<Security>("/account/security", token);
    const closed = data && data.twoFactorRequired && !data.twoFactor;
    // After a failure the pages inside say what is wrong.
    const opens = error !== undefined || (data !== undefined && !closed);
    useEffect(() => { if (opens) onOpen(); }, [opens, onOpen]);
    return closed ? (
        <Page narrow>
            <title>Two-step sign-in - Asp Core E-shop</title>
            <PageHeader title="Turn on two-step sign-in first" />
            <p className="mb-6">Here are the orders and the data of your customers, so a password alone does not open this area. You need an app on your phone that shows codes.</p>
            <ButtonLink variant="primary" to="/account/security">Turn it on</ButtonLink>
        </Page>
    ) : null;
}

/** The area of the owner. Lets nobody else in, although it is the server that protects the data. */
function ManageArea() {
    const { session, token, expire, signOut } = useShop();
    const { pathname, search } = useLocation();
    const [account] = useState(session?.email);

    // When the server no longer accepts the sign-in, the page stays with all that was typed, and a dialog asks for a new one.
    const [expired, setExpired] = useState(false);
    const [asking, setAsking] = useState(false);
    useEffect(() => {
        if (session) setExpired(false);
    }, [session]);

    const latest = useRef(token);
    useLayoutEffect(() => { latest.current = token; }, [token]);
    /** The server has refused the sign-in that `used` stands for. */
    const refused = useCallback((used?: Token) => {
        // A late answer about the old sign-in says nothing about a new one.
        if (latest.current !== used) return;
        setExpired(true);
        setAsking(true);
        expire();
    }, [expire]);
    const send = useCallback(async <T,>(path: string, options?: Omit<Options, "token">) => {
        const used = latest.current;
        try {
            return await request<T>(`/manage${path}`, { ...options, token: used });
        } catch (error) {
            if (!(error instanceof ApiError) || error.status !== 401) throw error;
            refused(used);
            throw new ApiError(401, "You were signed out. Sign in and try again.");
        }
    }, [refused]);

    const unsaved = useRef(false);
    const [signingOut, setSigningOut] = useState(false);
    const blocker = useBlocker(({ currentLocation: from, nextLocation: to }) =>
        unsaved.current && (from.pathname !== to.pathname || from.search !== to.search));
    useEffect(() => {
        const ask = (event: Event) => {
            if (unsaved.current) event.preventDefault();
        };
        window.addEventListener("beforeunload", ask);
        return () => window.removeEventListener("beforeunload", ask);
    }, []);

    const signedIn = session !== null;
    const manage = useMemo(() => ({
        signedIn, send, askToSignIn: () => setAsking(true), setUnsaved: (value: boolean) => { unsaved.current = value; },
    }), [signedIn, send]);

    if (!session && !expired) return account
        ? <Navigate to="/" replace />
        : <Navigate to="/sign-in" replace state={{ from: pathname + search }} />;
    if (session && !isOwner(session)) return (
        <Page narrow>
            <title>Only for the owner - Asp Core E-shop</title>
            <PageHeader title="Only for the owner of the shop" />
            <p className="mb-6">You are signed in as <span className="wrap-anywhere">{session.email}</span>, which is the account of a customer.</p>
            <ButtonLink variant="primary" to="/">Back to the shop</ButtonLink>
        </Page>
    );

    const stay = () => {
        blocker.reset?.();
        setSigningOut(false);
    };
    const end = () => {
        // Also after the sign-in has ended by itself: whoever signs out does not want to sign in again.
        setExpired(false);
        signOut();
    };
    const leave = () => {
        unsaved.current = false;
        if (signingOut) end();
        else blocker.proceed?.();
    };
    return (
        <ManageContext value={manage}>
            <div className="dense flex-1 md:grid md:grid-cols-[13rem_minmax(0,1fr)]">
                <Menu onSignOut={() => unsaved.current ? setSigningOut(true) : end()} />
                <main className="min-w-0 px-2.5 py-4 sm:p-5">
                    <Done />
                    <Routes>
                        <Route index element={<StartPage />} />
                        <Route path="offers/templates" element={<OfferTemplates />} />
                        <Route path=":section" element={<InSection page={section => {
                            const List = lists[section.path] ?? ListPage;
                            return <List key={section.path} section={section} />;
                        }} />} />
                        <Route path=":section/:id" element={<InSection page={(section, id, visit) => {
                            const Intro = intros[section.path];
                            if (id === "new" && section.canAdd !== false) return <NewPage key={visit} section={section} Intro={Intro} />;
                            return /^\d{1,9}$/.test(id)
                                ? <EditPage key={visit} section={section} id={Number(id)} Intro={Intro} Extras={extras[section.path]} />
                                : <NotFound />;
                        }} />} />
                        <Route path="*" element={<NotFound />} />
                    </Routes>
                </main>
                <LiveOrders token={token} onRefused={refused} />
                {(blocker.state === "blocked" || signingOut) && (
                    <Dialog title="Leave without saving?" onClose={stay}>
                        <p className="mb-4">Your changes on this page are not saved.</p>
                        <div className="flex flex-wrap gap-3">
                            <Button type="button" variant="primary" onClick={stay} data-autofocus>Keep editing</Button>
                            <Button type="button" onClick={leave}>Leave without saving</Button>
                        </div>
                    </Dialog>
                )}
                {!session && asking && (
                    <Dialog title="Sign in again" onClose={() => setAsking(false)}>
                        <p className="mb-4">Your sign-in has ended. What you typed is still here.</p>
                        <SignInForm account={account} />
                    </Dialog>
                )}
            </div>
        </ManageContext>
    );
}

/** What was just done. Always on the page: screen readers only announce changes inside an existing element. */
function Done() {
    const { state, key } = useLocation() as { state: { done?: string } | null; key: string };
    // The browser keeps the text with the page, and has it again after going back or loading the page again.
    const text = useNavigationType() === "POP" ? undefined : state?.done;
    const message = useRef<HTMLParagraphElement>(null);
    // The button that was pressed is gone, and the keyboard would start again at the top of the page.
    useEffect(() => {
        if (document.activeElement === document.body) message.current?.focus();
    }, [key]);
    return (
        <div role="status">
            {text && <p ref={message} tabIndex={-1} className="mb-4 rounded-md bg-good/15 px-4 py-2.5 font-semibold wrap-anywhere text-good">{text}</p>}
        </div>
    );
}

function InSection({ page }: { page: (section: Section, id: string, visit: string) => ReactNode }) {
    const { section: path, id = "" } = useParams();
    // Every visit to a form starts anew, also when it leads to the same address, as after "Save and add another".
    const { key } = useLocation();
    const section = sections.find(s => s.path === path);
    return section ? page(section, id, key) : <NotFound />;
}

const entry = "block rounded-md px-3 py-1.5 text-on-header-muted hover:bg-strip hover:text-on-header aria-[current=page]:bg-action aria-[current=page]:font-semibold aria-[current=page]:text-action-ink max-md:py-2.5";

/** Beside the page, or on a small screen below a bar with a button. */
function Menu({ onSignOut }: { onSignOut: () => void }) {
    const { open, setOpen, menu, button } = useMenu();
    return (
        <header ref={menu} className="on-header relative bg-header text-on-header">
            <div className="md:sticky md:top-0 md:max-h-dvh md:overflow-y-auto">
                <div className="flex items-center justify-between gap-4 px-2.5 py-2 sm:px-5 md:px-3 md:pt-4">
                    <Link to="/manage" className="rounded-sm px-3 py-1 text-[1.125rem] font-extrabold tracking-[-0.03em] max-md:px-0">Asp Core E-shop</Link>
                    <button ref={button} type="button" aria-expanded={open} aria-controls="manage-menu" onClick={() => setOpen(!open)}
                        className="flex min-h-11 items-center gap-1.5 rounded-sm font-bold underline-offset-4 hover:underline md:hidden">
                        <MenuIcon className="size-5" />
                        Menu
                    </button>
                </div>
                <div id="manage-menu" className={`bg-header px-3 pb-4 max-md:absolute max-md:inset-x-0 max-md:top-full max-md:z-10 max-md:max-h-[75dvh] max-md:overflow-y-auto max-md:overscroll-contain max-md:shadow-over ${open ? "" : "max-md:hidden"}`}>
                    <nav aria-label="Manage shop">
                        {groups.map(({ name, sections }) => (
                            <section key={name} className="mt-3">
                                <h2 className="px-3 pb-1 text-[0.875rem] font-bold tracking-normal">{name}</h2>
                                <ul>{sections.map(s => <li key={s.path}><NavLink to={`/manage/${s.path}`} className={entry}>{s.title}</NavLink></li>)}</ul>
                            </section>
                        ))}
                    </nav>
                    <div className="mt-4 border-t border-on-header-muted/35 pt-3">
                        <Link to="/" className={entry}>View shop</Link>
                        <button type="button" onClick={onSignOut} className={`${entry} w-full text-left`}>Sign out</button>
                    </div>
                </div>
            </div>
        </header>
    );
}

/** Whoever gets into this account has the whole shop. Without an answer there is no hint, and nothing else is missing. */
function TwoStepHint({ token }: { token: Token }) {
    const { data } = useApi<Security>("/account/security", token);
    if (!data || data.twoFactor) return null;
    return (
        <Panel className="mb-4">
            <p>Your password alone opens this area. <TextLink to="/account/security">Turn on two-step sign-in</TextLink> to protect the shop and the data of your customers.</p>
        </Panel>
    );
}

function StartPage() {
    const { token } = useShop();
    return <>
        <title>Manage Asp Core E-shop</title>
        <PageHeader title="Manage shop" />
        {token && <TwoStepHint token={token} />}
        <div className="grid items-start gap-4 lg:grid-cols-3">
            {groups.map(({ name, sections }) => (
                <Panel key={name} title={name}>
                    <ul className="divide-y divide-line">
                        {sections.map(s => (
                            <li key={s.path} className="flex items-center justify-between gap-4 py-1">
                                <TextLink alone to={`/manage/${s.path}`}>{s.title}</TextLink>
                                {s.canAdd !== false && <ButtonLink variant="quiet" to={`/manage/${s.path}/new`} aria-label={`Add ${s.singular}`}>Add</ButtonLink>}
                            </li>
                        ))}
                    </ul>
                </Panel>
            ))}
        </div>
    </>;
}

function NotFound() {
    return <>
        <title>Page not found - Manage Asp Core E-shop</title>
        <PageHeader title="Page not found" />
        <Panel><p>The address may be mistyped. <TextLink to="/manage">Go to the start page</TextLink></p></Panel>
    </>;
}
