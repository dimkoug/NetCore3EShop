import type { ReactNode } from "react";
import { money, type OrderContent as Content, type OrderStatus } from "../api";
import { Badge } from "../ui/Badge";
import { Panel } from "../ui/Panel";
import { deliveries, payments } from "./CartOptions";

export const orderStatuses: Record<OrderStatus, string> = {
    Received: "Received", Sent: "On its way", Delivered: "Delivered", ReturnRequested: "Return requested", Returned: "Returned", Cancelled: "Cancelled",
};
const tones: Partial<Record<OrderStatus, "good" | "warning">> = { Sent: "good", Delivered: "good", ReturnRequested: "warning" };

export const OrderStatusBadge = ({ status }: { status: OrderStatus }) => <Badge tone={tones[status]}>{orderStatuses[status]}</Badge>;

/** What was ordered and how the total comes about. Only to read: titles and prices are those of the moment of the order. */
export function OrderContent({ content, total, className }: { content: Content; total: number; className?: string }) {
    const others = content.offers.filter(o => o.effect !== "Price");
    return (
        <Panel title="Products" className={className}>
            <table className="w-full text-left">
                <tbody>
                    {content.lines.map((line, i) => <Row key={i} name={`${line.quantity} × ${line.title}`}>{line.price === 0 ? "Gift" : money(line.subtotal)}</Row>)}
                    {content.offers.filter(o => o.effect === "Price").map((offer, i) => <Row key={i} name={offer.title} look="text-good">{`−${money(offer.amount)}`}</Row>)}
                    <Row name={`Delivery, ${deliveries[content.delivery].toLowerCase()}`}>{money(content.deliveryCost)}</Row>
                    <Row name="Total" look="font-bold">{money(total)}</Row>
                    <Row name={`To be paid by ${payments[content.payment].toLowerCase()}${content.creditUsed > 0 ? `, after ${money(content.creditUsed)} credit` : ""}`}>
                        {money(content.amountDue)}
                    </Row>
                </tbody>
            </table>
            {others.length > 0 && <p className="mt-3 wrap-anywhere">{`Also used: ${others.map(o => o.title).join(", ")}`}</p>}
        </Panel>
    );
}

function Row({ name, look = "", children }: { name: string; look?: string; children: ReactNode }) {
    return (
        <tr className={`border-b border-line last:border-0 ${look}`}>
            <th scope="row" className={`py-2 pr-6 wrap-anywhere ${look.includes("font-bold") ? "" : "font-normal"}`}>{name}</th>
            <td className="py-2 text-right whitespace-nowrap tabular-nums">{children}</td>
        </tr>
    );
}
