import { useEffect } from "react";
import { Navigate } from "react-router";
import { request, useApi, type ProductSummary, type Token } from "../api";
import { LoadError } from "../components/LoadError";
import { Page } from "../components/Page";
import { ProductCard } from "../components/ProductCard";
import { useSending } from "../components/useSending";
import { useShop } from "../shop";
import { Button, ButtonLink } from "../ui/Button";
import { EmptyState } from "../ui/EmptyState";
import { FormError } from "../ui/Field";
import { PageHeader } from "../ui/PageHeader";
import { Panel } from "../ui/Panel";

export function WishListPage() {
    const { token } = useShop();
    return token ? <Wishes token={token} /> : <Navigate to="/sign-in" replace state={{ from: "/account/wishes" }} />;
}

function Wishes({ token }: { token: Token }) {
    const { expire } = useShop();
    const { data, error, retry } = useApi<ProductSummary[]>("/account/wishes", token);
    const { busy, message, send } = useSending();
    const expired = error?.status === 401;
    useEffect(() => { if (expired) expire(); }, [expired, expire]);
    if (error) return expired ? null : <LoadError retry={retry} />;
    return (
        <Page>
            <title>Wish list - Asp Core E-shop</title>
            <PageHeader title="Wish list" />
            <FormError message={message()} />
            {data?.length === 0 && <EmptyState title="Your wish list is empty." action={<ButtonLink to="/products" variant="primary">Browse products</ButtonLink>} />}
            {data && data.length > 0 && (
                <Panel>
                    <ul className="grid grid-cols-2 gap-x-3 gap-y-6 sm:gap-x-4.5 sm:gap-y-7 md:grid-cols-4 xl:grid-cols-5">
                        {data.map(product => (
                            <li key={product.id} className="flex flex-col gap-1">
                                <div className="flex-1"><ProductCard product={product} /></div>
                                <Button type="button" variant="quiet" busy={busy} aria-label={`Remove ${product.title}`} onClick={() => send(async () => {
                                    await request(`/account/wishes/${product.id}`, { method: "DELETE", token });
                                    retry();
                                })}>Remove</Button>
                            </li>
                        ))}
                    </ul>
                </Panel>
            )}
        </Page>
    );
}
