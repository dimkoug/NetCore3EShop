import type { ReactNode } from "react";
import { money, type Cart } from "../api";
import { Saving } from "./Saving";

/** How the total of a cart comes about. */
export function CartTotals({ cart }: { cart: Cart }) {
    const offers = (effect: string) => cart.offers.filter(o => o.effect === effect);
    return (
        <div>
            <dl className="space-y-2">
                {cart.gifts.map(gift => <Row key={gift.productId} label={gift.title} saving>Free</Row>)}
                <Row label="Products">{money(cart.subtotal)}</Row>
                {offers("Price").map((offer, i) => <Row key={i} label={offer.title} saving>{`−${money(offer.amount)}`}</Row>)}
                <Row label={cart.deliveryMethod === "Express" ? "Next-day delivery" : "Delivery"}>{cart.delivery ? money(cart.delivery) : "Free"}</Row>
                {offers("Cashback").map((offer, i) => (
                    <Row key={i} label={`${offer.title}: credit for your next order`} saving>{money(offer.amount)}</Row>
                ))}
            </dl>
            <p className="mt-4 border-t-2 border-ink pt-4 text-right font-display text-price font-extrabold">{`Total ${money(cart.total)}`}</p>
            {cart.creditUsed > 0 && <>
                <p className="mt-2 text-right tabular-nums">{`Paid with credit ${money(cart.creditUsed)}`}</p>
                <p className="text-right text-xl font-bold tabular-nums">{`To pay ${money(cart.amountDue)}`}</p>
            </>}
        </div>
    );
}

function Row({ label, saving = false, children }: { label: string; saving?: boolean; children: ReactNode }) {
    return (
        <div className="flex justify-between gap-6">
            <dt className="min-w-0 wrap-break-word">{label}</dt>
            <dd className="shrink-0 font-semibold tabular-nums">{saving ? <Saving>{children}</Saving> : children}</dd>
        </div>
    );
}
