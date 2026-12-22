import { useState, type FormEvent, type ReactNode } from "react";
import { money, type Cart, type Choices, type Delivery, type Payment } from "../api";
import { useShop } from "../shop";

export const deliveries: Record<Delivery, string> = { Standard: "Standard", Express: "Next day" };
export const payments: Record<Payment, string> = { BankTransfer: "Bank transfer", CashOnDelivery: "Cash on delivery" };

export function DeliveryAndPayment({ cart }: { cart: Cart }) {
    const { choose } = useShop();
    const { deliveryMethod: delivery, payment, useCredit } = cart;
    const change = (choice: Partial<Choices>) => choose({ delivery, payment, useCredit, ...choice });

    return (
        <>
            <fieldset>
                <legend className="mb-1 font-semibold">Delivery</legend>
                {cart.deliveryOptions.map(({ method, cost }) => (
                    <Option key={method} type="radio" name="delivery" checked={method === delivery} onChange={() => change({ delivery: method })}>
                        {`${deliveries[method]}, ${money(cost)}`}
                    </Option>
                ))}
            </fieldset>
            <fieldset>
                <legend className="mb-1 font-semibold">Payment</legend>
                {(Object.keys(payments) as Payment[]).map(method => (
                    <Option key={method} type="radio" name="payment" checked={method === payment} onChange={() => change({ payment: method })}>
                        {payments[method]}
                    </Option>
                ))}
                {cart.credit !== null && cart.credit > 0 && (
                    <Option type="checkbox" name="useCredit" checked={useCredit} onChange={() => change({ useCredit: !useCredit })}>
                        {`Use my credit of ${money(cart.credit)}`}
                    </Option>
                )}
            </fieldset>
        </>
    );
}

/** Everything besides the products that decides the price: delivery, payment, credit, codes and points. */
export function CartOptions({ cart }: { cart: Cart }) {
    const { redeem } = useShop();
    return (
        <div className="max-w-md flex-1 space-y-6">
            <DeliveryAndPayment cart={cart} />
            <Codes codes={cart.codes} />
            {cart.pointsOffers.length > 0 && (
                <section>
                    <h2 className="mb-1">{`Your ${cart.points} points`}</h2>
                    <ul className="space-y-2">
                        {cart.pointsOffers.map(({ offerId, title, points, chosen, affordable }) => (
                            <li key={offerId} className="flex flex-wrap items-center gap-3">
                                {`${title} for ${points} points`}
                                <button type="button" className="button px-3 py-1 text-sm" disabled={!chosen && !affordable}
                                    aria-label={`${chosen ? "Do not use" : "Use"} points for ${title}`}
                                    onClick={() => redeem(offerId, !chosen)}>{chosen ? "Do not use" : "Use"}</button>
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
        <div>
            <form onSubmit={onSubmit}>
                <label htmlFor="code" className="font-semibold">Coupon code or voucher</label>
                <div className="mt-1 flex gap-2">
                    <input id="code" className="field mt-0" value={text} onChange={e => setText(e.target.value)}
                        maxLength={50} autoComplete="off" autoCapitalize="characters" required />
                    <button className="button shrink-0">Add code</button>
                </div>
            </form>
            <ul>
                {codes.map(({ code, applied }) => (
                    <li key={code} className="mt-2 flex flex-wrap items-center gap-x-2">
                        <strong>{code}</strong>
                        <span className={applied ? "text-spruce" : "text-muted"}>{applied ? "is used" : "does not count for this cart now"}</span>
                        <button type="button" className="text-link" aria-label={`Remove code ${code}`} onClick={() => removeCode(code)}>Remove</button>
                    </li>
                ))}
            </ul>
        </div>
    );
}

interface OptionProps { type: "radio" | "checkbox"; name: string; checked: boolean; onChange: () => void; children: ReactNode }

function Option({ children, ...input }: OptionProps) {
    return <label className="flex items-center gap-2 py-0.5"><input {...input} className="size-4 accent-spruce" />{children}</label>;
}
