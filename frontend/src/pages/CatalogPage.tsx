import { useState } from "react";
import { useSearchParams } from "react-router";
import { useApi, type Category, type Filter, type ProductList } from "../api";
import { LoadError } from "../components/LoadError";
import { ProductGrid } from "../components/ProductGrid";
import { Button } from "../ui/Button";
import { EmptyState } from "../ui/EmptyState";
import { Choice } from "../ui/Field";
import { PageHeader } from "../ui/PageHeader";
import { Pager } from "../ui/Pager";
import { NotFoundPage } from "./NotFoundPage";

/** All products, search results or one category. What is shown is in the address, so it can be shared and bookmarked. */
export function CatalogPage({ categoryId }: { categoryId?: number }) {
    const [params, setParams] = useSearchParams();
    const q = params.get("q");
    const chosen = params.getAll("attribute");

    const query = new URLSearchParams(params);
    if (categoryId) query.set("categoryId", String(categoryId));
    const products = useApi<ProductList>(`/products${query.size ? `?${query}` : ""}`);
    const filters = useApi<Filter[]>(`/filters${categoryId ? `?categoryId=${categoryId}` : ""}`);

    if (filters.error?.status === 404) return <NotFoundPage />;
    if (products.error) return <LoadError retry={products.retry} />;

    const title = q ? `Results for “${q}”` : "All products";
    const { data } = products;

    function toggle(value: string) {
        const next = new URLSearchParams(params);
        next.delete("page");
        next.delete("attribute");
        const values = chosen.includes(value) ? chosen.filter(v => v !== value) : [...chosen, value];
        values.forEach(v => next.append("attribute", v));
        setParams(next);
    }

    return (
        <>
            {categoryId ? <CategoryTitle id={categoryId} /> : <><title>{`${title} - Asp Core E-shop`}</title><PageHeader title={title} /></>}
            <div className="grid gap-x-10 gap-y-6 lg:grid-cols-[12rem_1fr]">
                <Filters filters={filters.data} chosen={chosen} toggle={toggle} />
                <section aria-label="Products" aria-busy={products.loading} className={`min-w-0 ${products.loading && data ? "opacity-60" : ""}`}>
                    {data?.items.length === 0 && <EmptyState title="No products found">Try another word or fewer filters.</EmptyState>}
                    {data && <ProductGrid products={data.items} />}
                    {data && <Pager page={data.page} totalPages={data.totalPages} />}
                </section>
            </div>
        </>
    );
}

function CategoryTitle({ id }: { id: number }) {
    const { data } = useApi<Category[]>("/categories");
    const title = data && find(data, id)?.title;
    return <>{title && <title>{`${title} - Asp Core E-shop`}</title>}<PageHeader title={title ?? "\u00a0"} /></>;
}

function find(categories: Category[], id: number): Category | undefined {
    for (const category of categories) {
        const found = category.id === id ? category : find(category.children, id);
        if (found) return found;
    }
}

interface FiltersProps { filters?: Filter[]; chosen: string[]; toggle: (value: string) => void }

/** Beside the products on wide screens, behind a button on small ones. */
function Filters({ filters = [], chosen, toggle }: FiltersProps) {
    const [open, setOpen] = useState(false);
    return (
        <div>
            <Button type="button" className="lg:hidden" aria-expanded={open} aria-controls="filters" onClick={() => setOpen(!open)}>
                Filters{chosen.length > 0 && ` (${chosen.length})`}
            </Button>
            <div id="filters" className={`mt-5 grid-cols-2 items-start gap-6 sm:grid-cols-3 lg:mt-0 lg:grid lg:grid-cols-1 ${open ? "grid" : "hidden"}`}>
                {filters.map(filter => (
                    <fieldset key={filter.title} className="min-w-0">
                        <legend className="mb-1 text-lg font-bold">{filter.title}</legend>
                        {filter.values.map(value => (
                            <Choice key={value} type="checkbox" checked={chosen.includes(value)} onChange={() => toggle(value)}>{value}</Choice>
                        ))}
                    </fieldset>
                ))}
            </div>
        </div>
    );
}
