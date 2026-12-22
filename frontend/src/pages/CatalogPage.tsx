import { useState } from "react";
import { Link, useSearchParams } from "react-router";
import { useApi, type Category, type Filter, type ProductList } from "../api";
import { LoadError } from "../components/LoadError";
import { Shelf } from "../components/Shelf";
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

    function pageLink(page: number) {
        const next = new URLSearchParams(params);
        next.set("page", String(page));
        return `?${next}`;
    }

    return (
        <>
            {categoryId ? <CategoryTitle id={categoryId} /> : <><title>{`${title} - Asp Core E-shop`}</title><h1>{title}</h1></>}
            <div className="mt-8 grid gap-8 lg:grid-cols-[12rem_1fr]">
                <Filters filters={filters.data} chosen={chosen} toggle={toggle} />
                <section aria-label="Products" aria-busy={products.loading} className={products.loading && data ? "opacity-60" : ""}>
                    {data?.items.length === 0 && <p>No products found. Try another word or fewer filters.</p>}
                    {data && <Shelf products={data.items} />}
                    {data && data.totalPages > 1 && (
                        <nav aria-label="Pages" className="mt-10 flex items-center justify-center gap-5">
                            {data.page > 1 && <Link className="button" to={pageLink(data.page - 1)}>Previous</Link>}
                            <span>Page {data.page} of {data.totalPages}</span>
                            {data.page < data.totalPages && <Link className="button" to={pageLink(data.page + 1)}>Next</Link>}
                        </nav>
                    )}
                </section>
            </div>
        </>
    );
}

function CategoryTitle({ id }: { id: number }) {
    const { data } = useApi<Category[]>("/categories");
    const title = data && find(data, id)?.title;
    return <>{title && <title>{`${title} - Asp Core E-shop`}</title>}<h1 className="min-h-10">{title}</h1></>;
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
            <button type="button" className="button lg:hidden" aria-expanded={open} aria-controls="filters" onClick={() => setOpen(!open)}>
                Filters{chosen.length > 0 && ` (${chosen.length})`}
            </button>
            <div id="filters" className={`mt-5 space-y-5 lg:mt-0 lg:block ${open ? "" : "hidden"}`}>
                {filters.map(filter => (
                    <fieldset key={filter.title}>
                        <legend className="mb-1 font-semibold">{filter.title}</legend>
                        {filter.values.map(value => (
                            <label key={value} className="flex items-center gap-2 py-0.5">
                                <input type="checkbox" checked={chosen.includes(value)} onChange={() => toggle(value)} className="size-4 accent-spruce" />
                                {value}
                            </label>
                        ))}
                    </fieldset>
                ))}
            </div>
        </div>
    );
}
