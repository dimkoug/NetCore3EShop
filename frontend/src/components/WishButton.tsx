import { useLocation } from "react-router";
import { request, useApi, type ProductSummary, type Token } from "../api";
import { useShop } from "../shop";
import { Button, ButtonLink } from "../ui/Button";
import { FormError } from "../ui/Field";
import { useSending } from "./useSending";

/** Puts a product on the wish list or takes it off. Guests sign in first, as the list belongs to an account. */
export function WishButton({ productId }: { productId: number }) {
    const { token } = useShop();
    const { pathname } = useLocation();
    return token ? <Toggle productId={productId} token={token} />
        : <ButtonLink to="/sign-in" state={{ from: pathname }} className="w-full">Add to wish list</ButtonLink>;
}

function Toggle({ productId, token }: { productId: number; token: Token }) {
    const { data, retry } = useApi<ProductSummary[]>("/account/wishes", token);
    const { busy, message, send } = useSending();
    if (!data) return null;
    const wished = data.some(p => p.id === productId);
    return <>
        <FormError message={message()} />
        <Button type="button" className="w-full" busy={busy} onClick={() => send(async () => {
            await request(`/account/wishes/${productId}`, { method: wished ? "DELETE" : "PUT", token });
            retry();
        })}>{wished ? "Remove from wish list" : "Add to wish list"}</Button>
    </>;
}
