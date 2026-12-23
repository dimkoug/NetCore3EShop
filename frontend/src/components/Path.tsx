import { Link } from "react-router";
import type { Category } from "../api";
import { useShop } from "../shop";

/** A category with those above it, the highest first. Empty if there is none with this id. */
export function pathTo(categories: Category[] = [], id: number | null): Category[] {
    for (const category of categories) {
        if (category.id === id) return [category];
        const below = pathTo(category.children, id);
        if (below.length) return [category, ...below];
    }
    return [];
}

/** The way to something in the tree of categories. */
export function Path({ to }: { to: number | null }) {
    const { categories } = useShop();
    const path = pathTo(categories.data, to);
    if (path.length === 0) return null;
    return (
        <nav aria-label="Path" className="mb-3 text-sm text-muted">
            <ol className="flex flex-wrap">
                {path.map(({ id, title }, i) => (
                    <li key={id} className="min-w-0 wrap-break-word">
                        {i > 0 && <span aria-hidden="true" className="mx-1.5">›</span>}
                        <Link to={`/category/${id}`} className="hover:text-link hover:underline">{title}</Link>
                    </li>
                ))}
            </ol>
        </nav>
    );
}
