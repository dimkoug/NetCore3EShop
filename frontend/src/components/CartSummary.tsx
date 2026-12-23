import type { ReactNode } from "react";
import { money, type Cart } from "../api";
import { Panel } from "../ui/Panel";
import { CartTotals } from "./CartTotals";

/** What is being bought and what it costs, beside the steps of the checkout. */
export function CartSummary({ cart, children }: { cart: Cart; children?: ReactNode }) {
    return (
        <Panel title="Your order" className="lg:sticky lg:top-4">
            <ul className="mb-3 divide-y divide-line border-b border-line">
                {cart.lines.map(({ productId, title, quantity, subtotal }) => (
                    <li key={productId} className="flex items-center gap-3 py-2.5 first:pt-0">
                        <span className="shrink-0 rounded-sm bg-picture p-1"><img src={cart.pictures[productId]} alt="" className="size-11 object-contain" /></span>
                        <div className="min-w-0 flex-1 leading-snug">
                            <p className="font-semibold wrap-break-word">{title}</p>
                            <p className="text-sm text-muted">{`Quantity ${quantity}`}</p>
                        </div>
                        <p className="shrink-0 tabular-nums">{money(subtotal)}</p>
                    </li>
                ))}
            </ul>
            <CartTotals cart={cart} />
            {children && <div className="mt-4 space-y-4">{children}</div>}
        </Panel>
    );
}
