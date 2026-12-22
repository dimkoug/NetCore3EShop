import { useEffect, useRef, useState } from "react";
import { NavLink, useLocation } from "react-router";
import { useApi, type Category } from "../api";
import { Button } from "../ui/Button";

/** The button and, below the header, all categories at once: nothing has to be unfolded, whatever their depth. */
export function CategoryMenu() {
    const [open, setOpen] = useState(false);
    const menu = useRef<HTMLDivElement>(null);
    const button = useRef<HTMLButtonElement>(null);
    const location = useLocation();
    useEffect(() => setOpen(false), [location]);

    // It covers the page, so it has to go when the visitor turns to something else.
    useEffect(() => {
        if (!open) return;
        const leave = (event: Event) => {
            if (!menu.current!.contains(event.target as Node)) setOpen(false);
        };
        const escape = (event: KeyboardEvent) => {
            if (event.key !== "Escape") return;
            setOpen(false);
            button.current!.focus();
        };
        document.addEventListener("pointerdown", leave);
        document.addEventListener("focusin", leave);
        document.addEventListener("keydown", escape);
        return () => {
            document.removeEventListener("pointerdown", leave);
            document.removeEventListener("focusin", leave);
            document.removeEventListener("keydown", escape);
        };
    }, [open]);

    return (
        <div ref={menu}>
            <button ref={button} type="button" aria-expanded={open} aria-controls="categories" onClick={() => setOpen(!open)}
                className="flex min-h-control items-center gap-2 rounded-md bg-action px-4 font-semibold text-action-ink hover:bg-action-hover">
                Categories
                <svg viewBox="0 0 12 8" aria-hidden="true" className={`w-3 fill-none stroke-current stroke-2 ${open ? "rotate-180" : ""}`}><path d="m1 1.5 5 5 5-5" /></svg>
            </button>
            {open && <Panel />}
        </div>
    );
}

function Panel() {
    const { data, error, retry } = useApi<Category[]>("/categories");
    return (
        <nav id="categories" aria-label="Categories"
            className="absolute inset-x-0 top-full z-10 max-h-[70dvh] overflow-y-auto overscroll-contain border-t border-line bg-page shadow-over">
            <div className="mx-auto min-h-32 max-w-7xl gap-8 px-4 py-6 sm:columns-3 sm:px-8 lg:columns-4">
                {error && <p>The categories could not be loaded. <Button type="button" variant="quiet" onClick={retry}>Try again</Button></p>}
                {data?.map(category => (
                    <section key={category.id} className={`mb-6 ${count(category) <= 12 ? "break-inside-avoid" : ""}`}>
                        {category.children.length === 0
                            ? <CategoryLink category={category} className="font-display text-heading font-bold" />
                            : <><h2 className="mb-1 break-after-avoid">{category.title}</h2><Branch categories={category.children} /></>}
                    </section>
                ))}
            </div>
        </nav>
    );
}

/** A small group stays in one column; a large one may continue in the next, or the columns would get too long. */
const count = ({ children }: Category): number => children.reduce((sum, child) => sum + count(child), 1);

/** Products are on the lowest level, so only categories without children are links. */
function Branch({ categories }: { categories: Category[] }) {
    return (
        <ul>
            {categories.map(category => category.children.length === 0
                ? <li key={category.id} className="break-inside-avoid"><CategoryLink category={category} /></li>
                : (
                    <li key={category.id} className="pt-1.5 pb-1">
                        <p className="break-after-avoid font-semibold text-muted">{category.title}</p>
                        <div className="pl-4"><Branch categories={category.children} /></div>
                    </li>
                ))}
        </ul>
    );
}

function CategoryLink({ category: { id, title }, className = "" }: { category: Category; className?: string }) {
    return (
        <NavLink to={`/category/${id}`}
            className={`-mx-2 block px-2 py-1.5 wrap-break-word -outline-offset-2 hover:underline aria-[current=page]:font-bold aria-[current=page]:underline ${className}`}>{title}</NavLink>
    );
}
