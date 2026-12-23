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

    if (failed && failed.status !== 401) return <div className="mt-4 max-w-3xl"><NotLoaded error={failed} retry={retry} /></div>;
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
            {data.length > 0 && (
                <Table caption="Vouchers" rows={data} rowKey={v => v.code} columns={[
                    { title: "Code", cell: v => <span className="font-mono">{v.code}</span> },
                    { title: "Used at (UTC)", nowrap: true, cell: v => v.usedAt ? timeText(v.usedAt) : "Not used" },
                ]} />
            )}
        </Panel>
    );
}
