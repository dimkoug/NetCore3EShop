import { useEffect, useState } from "react";
import { Link, Navigate, useSearchParams } from "react-router";
import { money, request, useApi, type MyOrder, type MyOrderSummary, type Token } from "../api";
import { day } from "../components/dates";
import { LoadError } from "../components/LoadError";
import { OrderContent, OrderStatusBadge } from "../components/OrderContent";
import { Page } from "../components/Page";
import { useSending } from "../components/useSending";
import { useShop } from "../shop";
import { Button, ButtonLink } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { EmptyState } from "../ui/EmptyState";
import { Field, FormError } from "../ui/Field";
import { PageHeader } from "../ui/PageHeader";
import { Pager } from "../ui/Pager";
import { Panel } from "../ui/Panel";
import { NotFoundPage } from "./NotFoundPage";

/** Loads something of the customer. An ended sign-in leads to a new one. */
function useMine<T>(path: string, token: Token) {
    const { expire } = useShop();
    const loaded = useApi<T>(path, token);
    const expired = loaded.error?.status === 401;
    useEffect(() => { if (expired) expire(); }, [expired, expire]);
    return { ...loaded, expired };
}

export function OrdersPage() {
    const { token } = useShop();
    return token ? <Orders token={token} /> : <Navigate to="/sign-in" replace state={{ from: "/account/orders" }} />;
}

function Orders({ token }: { token: Token }) {
    const page = Number(useSearchParams()[0].get("page")) || 1;
    const { data, error, expired, retry } = useMine<{ items: MyOrderSummary[]; totalCount: number; page: number; totalPages: number }>(`/account/orders?page=${page}`, token);
    if (error) return expired ? null : <LoadError retry={retry} />;
    return (
        <Page>
            <title>Your orders - Asp Core E-shop</title>
            <PageHeader title="Your orders" />
            {data?.totalCount === 0 && <EmptyState title="You have not ordered anything yet" action={<ButtonLink to="/products">See all products</ButtonLink>} />}
            <div className="space-y-2.5 sm:space-y-4">
                {data?.items.map(order => (
                    <article key={order.id} className="flex flex-wrap items-start justify-between gap-x-8 gap-y-2 rounded-md bg-panel p-4 sm:p-5">
                        <div className="min-w-0">
                            <h2 className="mb-1 flex flex-wrap items-center gap-x-3 gap-y-1">
                                <Link to={`/account/orders/${order.id}`} className="underline underline-offset-4">{`Order ${order.id}`}</Link> <OrderStatusBadge status={order.status} />
                            </h2>
                            <p className="text-muted">{day(order.placedAt)}</p>
                            <p className="mt-1 wrap-anywhere">{contents(order)}</p>
                        </div>
                        <p className="text-heading font-bold tabular-nums">{money(order.total)}</p>
                    </article>
                ))}
            </div>
            {data && <Pager page={data.page} totalPages={data.totalPages} />}
        </Page>
    );
}

function contents({ titles, quantity }: MyOrderSummary) {
    const more = quantity - titles.length;
    return titles.join(", ") + (titles.length > 0 && more > 0 ? ` and ${more} more` : "");
}

export function OrderPage({ id }: { id: number }) {
    const { token } = useShop();
    return token ? <Order id={id} token={token} /> : <Navigate to="/sign-in" replace state={{ from: `/account/orders/${id}` }} />;
}

function Order({ id, token }: { id: number; token: Token }) {
    const { data: order, error, expired, retry } = useMine<MyOrder>(`/account/orders/${id}`, token);
    const [asking, setAsking] = useState<"cancel" | "return">();
    if (error) return expired ? null : error.status === 404 ? <NotFoundPage /> : <LoadError retry={retry} />;
    if (!order) return null;

    const to = order.address;
    const lines = [`${to.firstName} ${to.lastName}`, to.addressLine1, to.addressLine2, `${to.zipCode} ${to.city}`, to.state, to.country, to.email, to.phoneNumber].filter(Boolean);
    return (
        <Page>
            <title>{`Order ${id} - Asp Core E-shop`}</title>
            <PageHeader title={`Order ${id}`} actions={<ButtonLink to="/account/orders">Your orders</ButtonLink>} />
            <div className="grid items-start gap-2.5 sm:gap-4.5 lg:grid-cols-[minmax(0,1fr)_24rem]">
                {order.content && <OrderContent content={order.content} total={order.total} />}
                <Panel>
                    <div className="space-y-4">
                        <p role="status"><OrderStatusBadge status={order.status} /></p>
                        <p>{`Ordered on ${day(order.placedAt)}`}{order.deliveredAt && <><br />{`Delivered on ${day(order.deliveredAt)}`}</>}</p>
                        <div>
                            <h2 className="mb-1 text-base">Send to</h2>
                            <address className="wrap-anywhere not-italic">{lines.map((line, i) => <div key={i}>{line}</div>)}</address>
                        </div>
                        {order.canCancel && <Button type="button" onClick={() => setAsking("cancel")}>Cancel order</Button>}
                        {order.canReturn && <Button type="button" onClick={() => setAsking("return")}>Return order</Button>}
                    </div>
                </Panel>
            </div>
            {asking && <ChangeDialog id={id} token={token} what={asking} onClose={() => setAsking(undefined)} onDone={() => { setAsking(undefined); retry(); }} />}
        </Page>
    );
}

interface ChangeProps { id: number; token: Token; what: "cancel" | "return"; onClose: () => void; onDone: () => void }

function ChangeDialog({ id, token, what, onClose, onDone }: ChangeProps) {
    const { busy, message, submit } = useSending();
    const [reason, setReason] = useState("");
    const send = submit(async () => {
        await request(`/account/orders/${id}/${what}`, { method: "POST", token, body: what === "return" ? { reason } : undefined });
        onDone();
    });
    return (
        <Dialog title={what === "cancel" ? "Cancel this order?" : "Return this order?"} busy={busy} onClose={onClose}>
            <form onSubmit={send} className="space-y-4">
                <FormError message={message()} />
                {what === "cancel" ? <p>You get back the points, credit and vouchers you used. This cannot be undone.</p> : <>
                    <p>You ask us to take back the whole order. We answer by email.</p>
                    <Field as="textarea" label="Reason" optional maxLength={1000} value={reason} onChange={e => setReason(e.target.value)} />
                </>}
                <Button variant="primary" busy={busy}>{what === "cancel" ? "Cancel order" : "Ask for a return"}</Button>
            </form>
        </Dialog>
    );
}
