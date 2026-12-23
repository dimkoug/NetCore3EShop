import { useCallback, useEffect, useId, useState, type KeyboardEvent } from "react";
import { useNavigate } from "react-router";
import { request, useLoaded, type Category, type ProductList } from "../api";
import { useShop } from "../shop";

/** Fewer letters cannot use the search indexes, and would read every product at every pause. */
const enough = 3;
const pause = 200;

/** The field of the search in the header. Suggests what a search would find first, and categories with that name. */
export function SearchField({ text, department }: { text: string; department: string }) {
    const navigate = useNavigate();
    const { categories } = useShop();
    const id = useId();
    const [typed, setTyped] = useState("");
    const [asked, setAsked] = useState("");
    const [open, setOpen] = useState(false);
    const [active, setActive] = useState(-1);

    useEffect(() => {
        const timer = setTimeout(() => setAsked(typed.trim()), pause);
        return () => clearTimeout(timer);
    }, [typed]);

    const path = asked.length < enough ? null
        : `/products?${new URLSearchParams({ q: asked, pageSize: "6", ...department && { categoryId: department } })}`;
    const found = useLoaded(path, useCallback((signal: AbortSignal) => request<ProductList>(path!, { signal }), [path]));

    const options = path === null || !found.data ? [] : [
        ...all(categories.data ?? []).filter(c => c.title.toLowerCase().includes(asked.toLowerCase())).slice(0, 3)
            .map(c => ({ to: `/category/${c.id}`, title: c.title, note: "Category" })),
        ...found.data.items.map(p => ({ to: `/product/${p.id}`, title: p.title, note: p.brand })),
    ];
    const shown = open && options.length > 0;
    // Another list has other things at the same places.
    useEffect(() => setActive(-1), [found.data, path]);

    function go(to: string) {
        setOpen(false);
        navigate(to);
    }
    function press(event: KeyboardEvent) {
        if (!shown) return;
        if (event.key === "ArrowDown" || event.key === "ArrowUp") {
            // One place more than there are options: the field itself.
            const places = options.length + 1, step = event.key === "ArrowDown" ? 1 : -1;
            setActive((active + 1 + step + places) % places - 1);
        } else if (event.key === "Enter" && options[active]) go(options[active].to);
        else if (event.key === "Escape") setOpen(false);
        else return;
        // Not also what the browser does: send the form, empty the field.
        event.preventDefault();
    }

    return <>
        <input name="q" type="search" defaultValue={text} aria-label="Search products" placeholder="Search products" autoComplete="off"
            role="combobox" aria-autocomplete="list" aria-expanded={shown} aria-controls={shown ? id : undefined}
            aria-activedescendant={shown && active >= 0 ? `${id}-${active}` : undefined}
            onChange={e => { setTyped(e.target.value); setOpen(true); }} onKeyDown={press} onBlur={() => setOpen(false)}
            className="min-w-0 flex-1 px-3.5 outline-none placeholder:text-muted" />
        {shown && (
            // Pressing the mouse must not take the focus from the field, which would close the list before the click.
            <ul id={id} role="listbox" aria-label="Suggestions" onMouseDown={e => e.preventDefault()}
                className="absolute inset-x-0 top-full z-20 mt-1.5 overflow-hidden rounded-lg bg-panel py-1.5 text-ink shadow-over">
                {options.map(({ to, title, note }, i) => (
                    <li key={to} id={`${id}-${i}`} role="option" aria-selected={i === active} onClick={() => go(to)}
                        className="flex min-h-11 cursor-pointer items-center justify-between gap-4 px-3.5 py-1.5 hover:bg-quiet aria-selected:bg-quiet">
                        <span className="min-w-0 wrap-break-word">{title}</span><span className="shrink-0 text-[0.9em] text-muted">{note}</span>
                    </li>
                ))}
            </ul>
        )}
    </>;
}

const all = (categories: Category[]): Category[] => categories.flatMap(c => [c, ...all(c.children)]);
