import { useEffect, useState, type FormEvent } from "react";
import { useSearchParams } from "react-router";
import { useApi, type Brand, type Filter, type ProductList } from "../api";
import { LoadError } from "../components/LoadError";
import { Page } from "../components/Page";
import { Path, pathTo } from "../components/Path";
import { ProductGrid } from "../components/ProductGrid";
import { useShop } from "../shop";
import { Button, ButtonLink } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { EmptyState } from "../ui/EmptyState";
import { Choice, Field } from "../ui/Field";
import { Pager } from "../ui/Pager";
import { Panel } from "../ui/Panel";
import { NotFoundPage } from "./NotFoundPage";

const sorts = [["", "Recommended"], ["priceUp", "Price: low to high"], ["priceDown", "Price: high to low"], ["newest", "Newest"]] as const;
const filterNames = ["attribute", "brand", "minPrice", "maxPrice"];

/** What the API can understand of an address, which anyone can write. */
function listQuery(params: URLSearchParams, within?: number) {
    const query = new URLSearchParams(params);
    const keep = (name: string, good: (value: string) => boolean) => {
        const values = query.getAll(name);
        if (values.every(good)) return;
        query.delete(name);
        values.filter(good).forEach(v => query.append(name, v));
    };
    keep("sort", value => sorts.some(([sort]) => sort !== "" && sort === value));
    keep("brand", value => /^\d{1,9}$/.test(value));
    keep("minPrice", isPrice);
    keep("maxPrice", isPrice);
    query.delete("category");
    if (within) query.set("categoryId", String(within));
    return query;
}
const isPrice = (value: string) => /^\d{1,9}(\.\d{1,2})?$/.test(value);

/** All products, search results or one category. What is shown is in the address, so it can be shared and bookmarked. */
export function CatalogPage({ categoryId }: { categoryId?: number }) {
    const [params, setParams] = useSearchParams();
    const { categories } = useShop();
    const q = params.get("q");

    // A search can stay within a department.
    const department = params.get("category") ?? "";
    const within = categoryId ?? (/^\d{1,9}$/.test(department) ? Number(department) : undefined);
    const query = listQuery(params, within);
    const products = useApi<ProductList>(`/products${query.size ? `?${query}` : ""}`);
    const scope = within ? `?categoryId=${within}` : "";
    const filters = useApi<Filter[]>(`/filters${scope}`);
    const brands = useApi<Brand[]>(`/brands${scope}`);

    if (filters.error?.status === 404) return <NotFoundPage />;
    if (products.error) return <LoadError retry={products.retry} />;

    const { data } = products;
    const placeTitle = within && pathTo(categories.data, within).at(-1)?.title;
    // Until the categories are there, the title of this one is not known.
    const title = q ? `Results for “${q}”` : within ? placeTitle : "All products";
    // Also with a filter in the address that does not exist here, or nobody could take it away.
    const chosen = query.getAll("attribute").length + query.getAll("brand").length + (query.has("minPrice") || query.has("maxPrice") ? 1 : 0);
    // Without a brand there is nothing to sell here.
    const hasFilters = !!filters.data?.length || !!brands.data?.length || chosen > 0;

    /** Another list starts at its first page. */
    function change(values: Record<string, string[]>) {
        const next = new URLSearchParams(params);
        next.delete("page");
        for (const [name, all] of Object.entries(values)) {
            next.delete(name);
            all.filter(Boolean).forEach(v => next.append(name, v));
        }
        setParams(next);
    }
    const choices = <Choices filters={filters.data} brands={brands.data} query={query} chosen={chosen} change={change} />;

    return (
        <Page>
            {title && <title>{`${title} - Asp Core E-shop`}</title>}
            {categoryId && pathTo(categories.data, categoryId).length > 1 && <Path to={categoryId} />}
            <div className="mb-3.5 flex flex-wrap items-center justify-between gap-x-6 gap-y-2">
                <div className="min-w-0">
                    <h1>{title ?? "\u00a0"}</h1>
                    <p className="min-h-6 text-muted">{data && data.totalCount > 0 && [
                        `${count(data.totalCount)}${q && placeTitle ? ` in ${placeTitle}` : ""}`, data.totalPages > 1 && data.page <= data.totalPages && `page ${data.page} of ${data.totalPages}`,
                    ].filter(Boolean).join(", ")}</p>
                </div>
                <div className="flex flex-wrap items-end gap-3">
                    {data && data.totalCount > 1 && (
                        <Field as="select" label="Sort by" value={query.get("sort") ?? ""} onChange={e => change({ sort: [e.target.value] })}>
                            {sorts.map(([sort, name]) => <option key={sort} value={sort}>{name}</option>)}
                        </Field>
                    )}
                    {hasFilters && <FilterDialog chosen={chosen} found={data?.totalCount}>{choices}</FilterDialog>}
                </div>
            </div>
            <div className={`grid items-start gap-4.5 ${hasFilters ? "lg:grid-cols-[13.5rem_minmax(0,1fr)]" : ""}`}>
                {hasFilters && <Panel title="Filters" className="max-lg:hidden">{choices}</Panel>}
                <section aria-label="Products" aria-busy={products.loading} className={`min-w-0 ${products.loading && data ? "opacity-60" : ""}`}>
                    {data?.totalCount === 0 && (
                        <EmptyState title="No products found" action={<ButtonLink to="/products">See all products</ButtonLink>}>
                            {chosen > 0 ? "Try fewer filters or another word." : q ? "Try another or a shorter word." : "There is nothing here at the moment."}
                        </EmptyState>
                    )}
                    {data && data.items.length > 0 && <Panel><ProductGrid products={data.items} beside={hasFilters} /></Panel>}
                    {data && <Pager page={data.page} totalPages={data.totalPages} />}
                </section>
            </div>
        </Page>
    );
}

const count = (products: number) => `${products} ${products === 1 ? "product" : "products"}`;

interface ChoicesProps {
    filters?: Filter[]; brands?: Brand[]; query: URLSearchParams; chosen: number; change: (values: Record<string, string[]>) => void;
}

function Choices({ filters = [], brands = [], query, chosen, change }: ChoicesProps) {
    const lists = [
        // One brand is no choice, unless it has to be taken away.
        ...brands.length > 1 || query.has("brand") ? [{ title: "Brand", name: "brand", values: brands.map(b => ({ value: String(b.id), text: b.title })) }] : [],
        ...filters.map(f => ({ title: f.title, name: "attribute", values: f.values.map(value => ({ value, text: value })) })),
    ];
    return (
        <div className="space-y-4">
            {lists.map(({ title, name, values }) => (
                <fieldset key={`${name} ${title}`} className="min-w-0">
                    <legend className="mb-0.5 font-semibold">{title}</legend>
                    {values.map(({ value, text }) => {
                        const all = query.getAll(name), checked = all.includes(value);
                        return (
                            <Choice key={value} type="checkbox" className="py-1!" checked={checked}
                                onChange={() => change({ [name]: checked ? all.filter(v => v !== value) : [...all, value] })}>
                                <span className="min-w-0 wrap-break-word">{text}</span>
                            </Choice>
                        );
                    })}
                </fieldset>
            ))}
            <PriceRange min={query.get("minPrice") ?? ""} max={query.get("maxPrice") ?? ""} change={change} />
            {chosen > 0 && <Button type="button" variant="quiet" className="-ml-2" onClick={() => change(Object.fromEntries(filterNames.map(name => [name, []])))}>Clear filters</Button>}
        </div>
    );
}

/** Applied with a button, because the list would jump with every digit. */
function PriceRange({ min, max, change }: { min: string; max: string; change: ChoicesProps["change"] }) {
    function apply(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const form = new FormData(event.currentTarget);
        change({ minPrice: [String(form.get("min"))], maxPrice: [String(form.get("max"))] });
    }
    const limits = { type: "number", min: 0, max: 999_999_999, step: "0.01", inputMode: "decimal", required: false } as const;
    return (
        // The key makes the fields follow the address.
        <form key={`${min} ${max}`} onSubmit={apply}>
            <fieldset className="min-w-0">
                <legend className="mb-0.5 font-semibold">Price</legend>
                <div className="grid grid-cols-2 gap-2">
                    <Field label="From €" name="min" defaultValue={min} {...limits} />
                    <Field label="To €" name="max" defaultValue={max} {...limits} />
                </div>
                <Button className="mt-2.5">Apply</Button>
            </fieldset>
        </form>
    );
}

/** On small screens there is no room for the filters beside the products. */
function FilterDialog({ chosen, found, children }: { chosen: number; found?: number; children: React.ReactNode }) {
    const [open, setOpen] = useState(false);
    const close = () => setOpen(false);
    // For example when a tablet is turned: this part is then hidden, and an open dialog would go on blocking the page.
    useEffect(() => {
        const wide = window.matchMedia("(min-width: 64rem)");
        const closeIfWide = (event: MediaQueryListEvent) => {
            if (event.matches) setOpen(false);
        };
        wide.addEventListener("change", closeIfWide);
        return () => wide.removeEventListener("change", closeIfWide);
    }, []);
    return (
        <div className="lg:hidden">
            <Button type="button" onClick={() => setOpen(true)}>Filters{chosen > 0 && ` (${chosen})`}</Button>
            {open && (
                <Dialog title="Filters" onClose={close}>
                    {children}
                    <Button type="button" variant="primary" className="mt-5 w-full" onClick={close}>{found === undefined ? "Show products" : `Show ${count(found)}`}</Button>
                </Dialog>
            )}
        </div>
    );
}
