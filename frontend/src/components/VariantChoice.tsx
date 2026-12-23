import { Link } from "react-router";
import type { Variant } from "../api";

const valueOf = (variant: Variant, name: string) => variant.values.find(v => v.name === name)?.value ?? "";

/** Leads to the same product in another colour or size. Each has a page, price and stock of its own. */
export function VariantChoice({ id, variants }: { id: number; variants: Variant[] }) {
    const current = variants.find(v => v.id === id);
    if (!current) return null;

    const names = [...new Set(variants.flatMap(v => v.values.map(({ name }) => name)))]
        .filter(name => new Set(variants.map(v => valueOf(v, name))).size > 1);
    const different = new Set(variants.map(v => JSON.stringify(names.map(name => valueOf(v, name))))).size === variants.length;
    if (!different) return <Group name="Variant" current={current} options={variants.map(v => ({ text: v.title, to: v }))} />;

    /** The one with this value that keeps most of the other choices. */
    function nearest(name: string, value: string) {
        const same = (v: Variant) => names.filter(other => valueOf(v, other) === valueOf(current!, other)).length;
        return variants.filter(v => valueOf(v, name) === value).reduce((best, v) => same(v) > same(best) ? v : best);
    }
    return names.map(name => (
        <Group key={name} name={name} current={current}
            options={[...new Set(variants.map(v => valueOf(v, name)))].filter(Boolean).map(value =>
                ({ text: value, to: valueOf(current, name) === value ? current : nearest(name, value) }))} />
    ));
}

function Group({ name, current, options }: { name: string; current: Variant; options: { text: string; to: Variant }[] }) {
    return (
        <fieldset className="mt-3.5">
            <legend className="mb-1.5 font-semibold">{name}</legend>
            <div className="flex flex-wrap gap-2">
                {options.map(({ text, to }) => (
                    <Link key={text} to={`/product/${to.id}`} aria-current={to === current || undefined}
                        className={`rounded-md border-2 px-3.5 py-1.5 aria-[current=true]:border-action aria-[current=true]:font-semibold ${to.soldOut ? "text-muted" : ""} ${to === current ? "" : "border-line hover:border-control"}`}>
                        {to.soldOut ? `${text} (sold out)` : text}
                    </Link>
                ))}
            </div>
        </fieldset>
    );
}
