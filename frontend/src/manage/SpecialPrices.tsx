import { useState, type FormEvent } from "react";
import { money } from "../api";
import { messageOf } from "../shop";
import { Button } from "../ui/Button";
import { Field, FormError } from "../ui/Field";
import { Panel } from "../ui/Panel";
import { Table } from "../ui/Table";
import { FieldInput, type Field as Description } from "./fields";
import { NotLoaded } from "./ListPage";
import { useManage, useManageApi, type Item } from "./manageApi";

interface SpecialPrice { productId: number; title: string; price: number; offerPrice: number }

const product: Description = { name: "productId", label: "Product", kind: "picker", source: "products", required: true };

/** Below the form of an offer that is saved with this type. Changes here are saved at once. */
export function SpecialPrices({ item }: { item: Item }) {
    return item.type === "SpecialPrices" && <Prices offer={item.id} />;
}

function Prices({ offer }: { offer: number }) {
    const { send } = useManage();
    const { data, error: failed, retry } = useManageApi<SpecialPrice[]>(`/offers/${offer}/prices`);
    const [chosen, setChosen] = useState<number | null>(null);
    const [price, setPrice] = useState("");
    // The picker looks up the name of a product only when it appears.
    const [round, setRound] = useState(0);
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState("");

    function fill(id: number | null, amount: string) {
        setChosen(id);
        setPrice(amount);
        setRound(r => r + 1);
        setError("");
    }
    async function change(work: () => Promise<unknown>, after?: () => void) {
        setBusy(true);
        setError("");
        try {
            await work();
            after?.();
        } catch (e) {
            setError(messageOf(e));
        } finally {
            setBusy(false);
            retry();
        }
    }
    function save(event: FormEvent) {
        event.preventDefault();
        if (chosen === null) return setError("Choose a product.");
        void change(() => send(`/offers/${offer}/prices/${chosen}`, { method: "PUT", body: { price: Number(price) } }), () => fill(null, ""));
    }

    if (failed) return <div className="mt-4 max-w-3xl"><NotLoaded error={failed} retry={retry} /></div>;
    if (!data) return null;
    return (
        <Panel title="Special prices" className="mt-4 max-w-3xl">
            <p className="text-muted">Changes here are saved at once. A product that has a price already gets the new one.</p>
            <form onSubmit={save} className="my-4 space-y-3">
                <FormError message={error} />
                <FieldInput key={round} field={product} value={chosen} onChange={id => setChosen(id as number | null)} onBusy={() => {}} />
                <div className="flex flex-wrap items-end gap-3">
                    <Field label="Special price in euros" type="number" min={0} step={0.01} className="w-48" value={price} onChange={e => setPrice(e.target.value)} />
                    <Button busy={busy}>Save price</Button>
                </div>
            </form>
            {data.length > 0 && (
                <Table caption="Special prices" rows={data} rowKey={p => p.productId} columns={[
                    { title: "Product", cell: p => p.title },
                    { title: "Normal price", nowrap: true, cell: p => money(p.price) },
                    { title: "Special price", nowrap: true, cell: p => <strong>{money(p.offerPrice)}</strong> },
                    {
                        title: "Actions", nowrap: true, cell: p => <>
                            <Button type="button" variant="quiet" aria-label={`Change the price of ${p.title}`} onClick={() => fill(p.productId, String(p.offerPrice))}>Change</Button>
                            <Button type="button" variant="quiet" aria-label={`Remove the price of ${p.title}`} busy={busy}
                                onClick={() => change(() => send(`/offers/${offer}/prices/${p.productId}`, { method: "DELETE" }))}>Remove</Button>
                        </>,
                    },
                ]} />
            )}
        </Panel>
    );
}
