import { useRef, useState, type FormEvent } from "react";
import { messageOf } from "../shop";
import { Button } from "../ui/Button";
import { Field, FormError } from "../ui/Field";
import { Panel } from "../ui/Panel";
import { Table } from "../ui/Table";
import { NotLoaded } from "./ListPage";
import { useManage, useManageApi, type Item } from "./manageApi";
import { timeText } from "./sections";

interface Voucher { code: string; usedAt: string | null }

/** Below the form of an offer that is saved as activated with vouchers: its codes, and a way to make more. */
export function Vouchers({ item }: { item: Item }) {
    return item.activation === "Voucher" && <Codes offer={item.id} />;
}

/** To customers who chose emails about offers. The server gives nobody a second voucher of the same offer. */
function EmailVouchers({ offer, onSent }: { offer: number; onSent: () => void }) {
    const { send } = useManage();
    const [group, setGroup] = useState("");
    const [busy, setBusy] = useState(false);
    const sending = useRef(false);
    const [error, setError] = useState("");
    const [done, setDone] = useState("");

    async function email(event: FormEvent) {
        event.preventDefault();
        // After it is done, the second click of a double click would only say that nobody is left.
        if (sending.current || done) return;
        sending.current = true;
        setBusy(true);
        setError("");
        setDone("");
        try {
            const { sent } = await send<{ sent: number }>(`/offers/${offer}/vouchers/email`, { method: "POST", body: { group: group.trim() || null } });
            setDone(sent === 0 ? "Nobody is left who wants such emails and has no voucher yet."
                : sent === 1 ? "1 customer gets an email with a voucher." : `${sent} customers get an email with a voucher.`);
            onSent();
        } catch (e) {
            setError(messageOf(e));
        } finally {
            sending.current = false;
            setBusy(false);
        }
    }

    return (
        <form onSubmit={email} className="my-4 space-y-3 border-t border-line pt-4">
            <p>Email a code to each customer who wants emails about offers. Nobody gets a second one for this offer.</p>
            <FormError message={error} />
            <div className="flex flex-wrap items-end gap-3">
                <Field label="Only this group" optional className="w-48" value={group} onChange={e => { setGroup(e.target.value); setDone(""); }} />
                <Button busy={busy}>Email vouchers</Button>
            </div>
            <p role="status" className="font-semibold text-good">{done}</p>
        </form>
    );
}

function Codes({ offer }: { offer: number }) {
    const { send } = useManage();
    const { data, error: failed, retry } = useManageApi<Voucher[]>(`/offers/${offer}/vouchers`);
    const [count, setCount] = useState("10");
    const [busy, setBusy] = useState(false);
    const sending = useRef(false);
    const [error, setError] = useState("");
    const [done, setDone] = useState("");

    async function create(event: FormEvent) {
        event.preventDefault();
        if (sending.current) return;
        sending.current = true;
        setBusy(true);
        setError("");
        setDone("");
        try {
            await send(`/offers/${offer}/vouchers`, { method: "POST", body: { count: Number(count) } });
            setDone(Number(count) === 1 ? "1 voucher is ready." : `${Number(count)} vouchers are ready.`);
            // An empty field cannot be sent, so the second click of a double click makes no more of them.
            setCount("");
            retry();
        } catch (e) {
            setError(messageOf(e));
        } finally {
            sending.current = false;
            setBusy(false);
        }
    }

    if (failed) return <div className="mt-4 max-w-3xl"><NotLoaded error={failed} retry={retry} /></div>;
    if (!data) return null;
    return (
        <Panel title="Vouchers" className="mt-4 max-w-3xl">
            <p>Each code works for one order. {data.filter(v => !v.usedAt).length} of {data.length} can still be used.</p>
            <form onSubmit={create} className="my-4 space-y-3">
                <FormError message={error} />
                <div className="flex flex-wrap items-end gap-3">
                    <Field label="New codes" type="number" min={1} max={500} className="w-32" value={count} onChange={e => setCount(e.target.value)} />
                    <Button busy={busy}>Generate vouchers</Button>
                </div>
                <p role="status" className="font-semibold text-good">{done}</p>
            </form>
            <EmailVouchers offer={offer} onSent={retry} />
            {data.length > 0 && (
                <Table caption="Vouchers" rows={data} rowKey={v => v.code} columns={[
                    { title: "Code", cell: v => <span className="font-mono">{v.code}</span> },
                    { title: "Used at (UTC)", nowrap: true, cell: v => v.usedAt ? timeText(v.usedAt) : "Not used" },
                ]} />
            )}
        </Panel>
    );
}
