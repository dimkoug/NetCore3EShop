import { useEffect, useState } from "react";
import { useSearchParams } from "react-router";
import { useApi, type Filter, type ProductList } from "../api";
import { LoadError } from "../components/LoadError";
import { Page } from "../components/Page";
import { Path, pathTo } from "../components/Path";
import { ProductGrid } from "../components/ProductGrid";
import { useShop } from "../shop";
import { Button, ButtonLink } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { EmptyState } from "../ui/EmptyState";
import { Choice } from "../ui/Field";
import { Pager } from "../ui/Pager";
import { Panel } from "../ui/Panel";
import { NotFoundPage } from "./NotFoundPage";

/** All products, search results or one category. What is shown is in the address, so it can be shared and bookmarked. */
export function CatalogPage({ categoryId }: { categoryId?: number }) {
    const [params, setParams] = useSearchParams();
    const { categories } = useShop();
    const q = params.get("q");
    const chosen = params.getAll("attribute");

    // A search can stay within a department.
    const department = params.get("category") ?? "";
    const within = categoryId ?? (/^\d{1,9}$/.test(department) ? Number(department) : undefined);
    const query = new URLSearchParams(params);
    query.delete("category");
    if (within) query.set("categoryId", String(within));
    const products = useApi<ProductList>(`/products${query.size ? `?${query}` : ""}`);
    const filters = useApi<Filter[]>(`/filters${within ? `?categoryId=${within}` : ""}`);

    if (filters.error?.status === 404) return <NotFoundPage />;
    if (products.error) return <LoadError retry={products.retry} />;

    const { data } = products;
    const place = within && pathTo(categories.data, within).at(-1)?.title;
    // Until the categories are there, the title of this one is not known.
    const title = q ? `Results for “${q}”` : within ? place : "All products";
    // Also with a filter in the address that does not exist here, or nobody could take it away.
    const hasFilters = !!filters.data?.length || chosen.length > 0;

    function choose(values: string[]) {
        const next = new URLSearchParams(params);
        next.delete("page");
        next.delete("attribute");
        values.forEach(v => next.append("attribute", v));
        setParams(next);
    }
    const choices = <Choices filters={filters.data} chosen={chosen} choose={choose} />;

    return (
        <Page>
            {title && <title>{`${title} - Asp Core E-shop`}</title>}
            {categoryId && pathTo(categories.data, categoryId).length > 1 && <Path to={categoryId} />}
            <div className="mb-3.5 flex flex-wrap items-center justify-between gap-x-6 gap-y-2">
                <div className="min-w-0">
                    <h1>{title ?? "\u00a0"}</h1>
                    <p className="min-h-6 text-muted">{data && data.totalCount > 0 && [
                        `${count(data.totalCount)}${q && place ? ` in ${place}` : ""}`, data.totalPages > 1 && data.page <= data.totalPages && `page ${data.page} of ${data.totalPages}`,
                    ].filter(Boolean).join(", ")}</p>
                </div>
                {hasFilters && <FilterDialog chosen={chosen.length} found={data?.totalCount}>{choices}</FilterDialog>}
            </div>
            <div className={`grid items-start gap-4.5 ${hasFilters ? "lg:grid-cols-[13.5rem_minmax(0,1fr)]" : ""}`}>
                {hasFilters && <Panel title="Filters" className="max-lg:hidden">{choices}</Panel>}
                <section aria-label="Products" aria-busy={products.loading} className={`min-w-0 ${products.loading && data ? "opacity-60" : ""}`}>
                    {data?.totalCount === 0 && (
                        <EmptyState title="No products found" action={<ButtonLink to="/products">See all products</ButtonLink>}>
                            {chosen.length > 0 ? "Try fewer filters or another word." : q ? "Try another or a shorter word." : "There is nothing here at the moment."}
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

interface ChoicesProps { filters?: Filter[]; chosen: string[]; choose: (values: string[]) => void }

function Choices({ filters = [], chosen, choose }: ChoicesProps) {
    return (
        <div className="space-y-4">
            {filters.map(filter => (
                <fieldset key={filter.title} className="min-w-0">
                    <legend className="mb-0.5 font-semibold">{filter.title}</legend>
                    {filter.values.map(value => (
                        <Choice key={value} type="checkbox" className="py-1!" checked={chosen.includes(value)}
                            onChange={() => choose(chosen.includes(value) ? chosen.filter(v => v !== value) : [...chosen, value])}>
                            <span className="min-w-0 wrap-break-word">{value}</span>
                        </Choice>
                    ))}
                </fieldset>
            ))}
            {chosen.length > 0 && <Button type="button" variant="quiet" className="-ml-2" onClick={() => choose([])}>Clear filters</Button>}
        </div>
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
