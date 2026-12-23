import { useRef, useState } from "react";
import type { OrderContent as Content, OrderStatus } from "../api";
import { OrderContent, OrderStatusBadge } from "../components/OrderContent";
import { messageOf } from "../shop";
import { Button } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { FormError } from "../ui/Field";
import { Panel } from "../ui/Panel";
import { NotLoaded } from "./ListPage";
import { useManage, useManageApi, type Item } from "./manageApi";

type Step = "Send" | "Deliver" | "Cancel" | "AcceptReturn" | "RefuseReturn";
const steps: Record<Step, string> = {
    Send: "Mark as sent", Deliver: "Mark as delivered", Cancel: "Cancel order", AcceptReturn: "Accept return", RefuseReturn: "Refuse return",
};
/** These give back points, credit and vouchers, so they are asked about first. */
const final: Partial<Record<Step, string>> = {
    Cancel: "The customer gets an email. Points, credit and vouchers are given back. This cannot be undone.",
    AcceptReturn: "The customer gets an email. Points, credit and vouchers are given back. Pay the money back yourself. This cannot be undone.",
};

/** Above the form of an order: where it is, and what to do next. It loads the order itself, so that the form keeps what was typed. */
export const OrderSteps = ({ item }: { item?: Item }) => item ? <Status id={item.id} /> : null;

function Status({ id }: { id: number }) {
    const { send } = useManage();
    const { data, error: failed, retry } = useManageApi<{ status: OrderStatus; steps: Step[]; returnReason: string | null }>(`/orders/${id}`);
    const [asking, setAsking] = useState<Step>();
    const [busy, setBusy] = useState(false);
    const sending = useRef(false);
    const [error, setError] = useState("");

    async function take(step: Step) {
        if (sending.current) return;
        sending.current = true;
        setBusy(true);
        setError("");
        try {
            await send(`/orders/${id}/steps`, { method: "POST", body: { step } });
        } catch (e) {
            setError(messageOf(e));
        } finally {
            sending.current = false;
            setBusy(false);
            setAsking(undefined);
            // After a refusal too: the customer may just have cancelled.
            retry();
        }
    }

    if (failed) return <div className="mb-4 max-w-3xl"><NotLoaded error={failed} retry={retry} /></div>;
    return (
        <Panel title="Status" className="mb-4 max-w-3xl">
            {data && <div className="space-y-4">
                <p role="status"><OrderStatusBadge status={data.status} /></p>
                {data.returnReason && <p className="wrap-anywhere whitespace-pre-line">{`Reason for the return: ${data.returnReason}`}</p>}
                <FormError message={error} />
                {data.steps.length > 0 && (
                    <div className="flex flex-wrap gap-3">
                        {data.steps.map((step, i) => (
                            <Button key={step} type="button" variant={i === 0 ? "primary" : "secondary"} busy={busy}
                                onClick={() => final[step] ? setAsking(step) : take(step)}>{steps[step]}</Button>
                        ))}
                    </div>
                )}
            </div>}
            {asking && (
                <Dialog title={`${steps[asking]}?`} busy={busy} onClose={() => setAsking(undefined)}>
                    <p className="mb-5">{final[asking]}</p>
                    <Button type="button" variant="primary" busy={busy} onClick={() => take(asking)}>{steps[asking]}</Button>
                </Dialog>
            )}
        </Panel>
    );
}

export function OrderProducts({ item }: { item: Item }) {
    const content = item.content as Content | null;
    return content && <OrderContent content={content} total={Number(item.orderTotal)} className="mt-4 max-w-3xl" />;
}
