import { useEffect, useState, type FormEvent } from "react";
import { messageOf } from "../shop";
import { Button } from "../ui/Button";
import { Field, FormError } from "../ui/Field";
import { Panel } from "../ui/Panel";
import { DeleteDialog } from "./DeleteDialog";
import { NotLoaded } from "./ListPage";
import { pictureAddress, useManage, useManageApi, type Option } from "./manageApi";
import { sections } from "./sections";

interface Product {
    stock: number | null;
    media: { id: number; mediaPath: string }[];
    attributes: { featureAttributeId: number; featureTitle: string; title: string }[];
}

/**
 * Below the form of a product: its stored pictures and its features. Changes here are saved at once. They load the product on
 * their own, so that the form above keeps what was typed.
 */
export function ProductExtras({ id }: { id: number }) {
    const { data, error, retry } = useManageApi<Product>(`/products/${id}`);
    if (error) return <div className="mt-4 max-w-3xl"><NotLoaded error={error} retry={retry} /></div>;
    if (!data) return null;
    return (
        <div className="mt-4 max-w-3xl space-y-4">
            <p className="text-muted">Changes below are saved at once.</p>
            <Stock id={id} stock={data.stock} reload={retry} />
            {data.media.length > 0 && <StoredPictures media={data.media} reload={retry} />}
            <Features id={id} attributes={data.attributes} reload={retry} />
        </div>
    );
}

/** Has a button of its own, because an order can change it while somebody fills in the form above. */
function Stock({ id, stock, reload }: { id: number; stock: number | null; reload: () => void }) {
    const { send } = useManage();
    const [typed, setTyped] = useState(String(stock ?? ""));
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState("");
    // A refusal stays on the page, with the number that caused it.
    useEffect(() => setTyped(String(stock ?? "")), [stock]);

    async function save(event: FormEvent) {
        event.preventDefault();
        setBusy(true);
        setError("");
        try {
            await send(`/products/${id}/stock`, { method: "PUT", body: { stock: typed === "" ? null : Number(typed), expected: stock } });
        } catch (e) {
            setError(messageOf(e));
        } finally {
            setBusy(false);
            reload();
        }
    }
    return (
        <Panel title="Stock">
            <p role="status">{stock === null ? "Not counted. It can always be ordered." : stock === 0 ? "Sold out." : `${stock} in stock.`}</p>
            <form onSubmit={save} className="mt-4 space-y-3">
                <FormError message={error} />
                <div className="flex flex-wrap items-end gap-3">
                    <Field label="Pieces in stock" type="number" min={0} max={1_000_000} step={1} required={false} className="w-40" value={typed} onChange={e => setTyped(e.target.value)} />
                    <Button busy={busy}>Save stock</Button>
                </div>
                <p className="text-muted">Orders take from it. Leave it empty to stop counting.</p>
            </form>
        </Panel>
    );
}

function StoredPictures({ media, reload }: { media: Product["media"]; reload: () => void }) {
    const [deleting, setDeleting] = useState<Product["media"][number]>();
    return (
        <Panel title="More pictures">
            <ul className="flex flex-wrap gap-3">
                {media.map((picture, i) => (
                    <li key={picture.id} className="flex flex-col items-center">
                        <img src={pictureAddress(picture.mediaPath)} alt={`Picture ${i + 1}`} className="size-24 rounded-md bg-picture object-contain p-1" />
                        <Button type="button" variant="quiet" aria-label={`Delete picture ${i + 1}`} onClick={() => setDeleting(picture)}>Delete</Button>
                    </li>
                ))}
            </ul>
            {deleting && (
                <DeleteDialog section={sections.find(s => s.path === "media")!} item={{ ...deleting }} onClose={() => setDeleting(undefined)} onDeleted={() => {
                    setDeleting(undefined);
                    reload();
                }} />
            )}
        </Panel>
    );
}

/** A feature, for example the colour, has a list of values; the product gets one of them. */
function Features({ id, attributes, reload }: { id: number; attributes: Product["attributes"]; reload: () => void }) {
    const { send } = useManage();
    const [feature, setFeature] = useState("");
    const [value, setValue] = useState("");
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState("");
    const features = useManageApi<Option[]>("/features/options");
    const chosen = useManageApi<{ attributes: Option[] }>(feature ? `/features/${feature}` : null);

    async function change(work: () => Promise<unknown>) {
        setBusy(true);
        setError("");
        try {
            await work();
            setValue("");
            reload();
        } catch (e) {
            setError(messageOf(e));
        } finally {
            setBusy(false);
        }
    }
    function add(event: FormEvent) {
        event.preventDefault();
        void change(() => send(`/products/${id}/attributes`, { method: "POST", body: { featureAttributeId: Number(value) } }));
    }

    return (
        <Panel title="Features">
            {attributes.length === 0 ? <p className="text-muted">None yet. Customers filter products by them.</p> : (
                <ul className="divide-y divide-line">
                    {attributes.map(a => (
                        <li key={a.featureAttributeId} className="flex items-center justify-between gap-4 py-1">
                            <span className="min-w-0 wrap-anywhere">{a.featureTitle}: <strong>{a.title}</strong></span>
                            <Button type="button" variant="quiet" aria-label={`Remove ${a.featureTitle}: ${a.title}`} busy={busy}
                                onClick={() => change(() => send(`/products/${id}/attributes/${a.featureAttributeId}`, { method: "DELETE" }))}>Remove</Button>
                        </li>
                    ))}
                </ul>
            )}
            <form onSubmit={add} className="mt-4 space-y-3">
                <FormError message={error || (features.error || chosen.error ? "The features could not be loaded. Load the page again." : "")} />
                <div className="flex flex-wrap items-end gap-3">
                    <Field as="select" label="Feature" className="min-w-40 flex-1" value={feature} onChange={e => {
                        setFeature(e.target.value);
                        setValue("");
                    }}>
                        <option value="">Choose…</option>
                        {features.data?.map(f => <option key={f.id} value={f.id}>{f.title}</option>)}
                    </Field>
                    {feature && (
                        <Field as="select" label="Value" className="min-w-40 flex-1" value={value} onChange={e => setValue(e.target.value)}>
                            <option value="">Choose…</option>
                            {/* While the next feature loads, the values of the last one must not be offered. */}
                            {!chosen.loading && chosen.data?.attributes.map(a => <option key={a.id} value={a.id}>{a.title}</option>)}
                        </Field>
                    )}
                    <Button busy={busy}>Add</Button>
                </div>
            </form>
        </Panel>
    );
}
