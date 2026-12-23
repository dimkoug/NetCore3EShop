import { useState, type FormEvent } from "react";
import { money, type Cart, type Choices, type Delivery, type Payment } from "../api";
import { useShop } from "../shop";
import { Badge } from "../ui/Badge";
import { Button } from "../ui/Button";
import { Choice, Field } from "../ui/Field";

export const deliveries: Record<Delivery, string> = { Standard: "Standard", Express: "Next day" };
export const deliveryNames: Record<Delivery, string> = { Standard: "Standard delivery", Express: "Next-day delivery" };
export const payments: Record<Payment, string> = { BankTransfer: "Bank transfer", CashOnDelivery: "Cash on delivery" };

export function DeliveryAndPayment({ cart }: { cart: Cart }) {
    const { choose } = useShop();
    const { deliveryMethod: delivery, payment, useCredit } = cart;
    const change = (choice: Partial<Choices>) => choose({ delivery, payment, useCredit, ...choice });

    return (
        <div className="grid gap-x-8 gap-y-6 sm:grid-cols-2">
            <fieldset>
                <legend className="mb-1 text-base font-bold">Delivery</legend>
                {cart.deliveryOptions.map(({ method, cost }) => (
                    <Choice key={method} type="radio" name="delivery" checked={method === delivery} onChange={() => change({ delivery: method })}>
                        {`${deliveries[method]}, ${money(cost)}`}
                    </Choice>
                ))}
            </fieldset>
            <fieldset>
                <legend className="mb-1 text-base font-bold">Payment</legend>
                {(Object.keys(payments) as Payment[]).map(method => (
                    <Choice key={method} type="radio" name="payment" checked={method === payment} onChange={() => change({ payment: method })}>
                        {payments[method]}
                    </Choice>
                ))}
                {cart.credit !== null && cart.credit > 0 && (
                    <Choice type="checkbox" name="useCredit" checked={useCredit} onChange={() => change({ useCredit: !useCredit })}>
                        {`Use my credit of ${money(cart.credit)}`}
                    </Choice>
                )}
            </fieldset>
        </div>
    );
}

/** Everything besides the products that decides the price: delivery, payment, credit, codes and points. */
export function CartOptions({ cart }: { cart: Cart }) {
    const { redeem } = useShop();
    return (
        <div className="space-y-7">
            <DeliveryAndPayment cart={cart} />
            <Codes codes={cart.codes} />
            {cart.pointsOffers.length > 0 && (
                <section>
                    <h2 className="mb-2">{`Your ${cart.points} points`}</h2>
                    <ul className="divide-y divide-line border-y border-line">
                        {cart.pointsOffers.map(({ offerId, title, points, chosen, affordable }) => (
                            <li key={offerId} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1 py-2">
                                <span className="min-w-0 wrap-break-word">{`${title} for ${points} points`}</span>
                                <Button type="button" disabled={!chosen && !affordable}
                                    aria-label={`${chosen ? "Do not use" : "Use"} points for ${title}`}
                                    onClick={() => redeem(offerId, !chosen)}>{chosen ? "Do not use" : "Use"}</Button>
                            </li>
                        ))}
                    </ul>
                </section>
            )}
        </div>
    );
}

function Codes({ codes }: { codes: Cart["codes"] }) {
    const { enterCode, removeCode } = useShop();
    const [text, setText] = useState("");

    async function onSubmit(event: FormEvent) {
        event.preventDefault();
        // A refused code stays in the field, so that a typing mistake can be corrected.
        if (await enterCode(text)) setText("");
    }

    return (
        <div className="max-w-md">
            <form onSubmit={onSubmit} className="flex items-end gap-2">
                <Field label="Coupon code or voucher" name="code" className="min-w-0 flex-1" value={text} onChange={e => setText(e.target.value)}
                    maxLength={50} autoComplete="off" autoCapitalize="characters" />
                <Button className="shrink-0">Add code</Button>
            </form>
            <ul>
                {codes.map(({ code, applied }) => (
                    <li key={code} className="mt-2 flex flex-wrap items-center gap-x-2">
                        <strong className="min-w-0 wrap-anywhere">{code}</strong>
                        <Badge tone={applied ? "good" : "neutral"}>{applied ? "is used" : "does not count for this cart now"}</Badge>
                        <Button type="button" variant="quiet" className="-ml-2" aria-label={`Remove code ${code}`} onClick={() => removeCode(code)}>Remove</Button>
                    </li>
                ))}
            </ul>
        </div>
    );
}
