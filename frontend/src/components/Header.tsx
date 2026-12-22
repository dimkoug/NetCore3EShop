import { useEffect, useState } from "react";
import { Link, useLocation, useNavigate, useSearchParams } from "react-router";
import { useApi, type Category } from "../api";
import { useShop } from "../shop";

export function Header() {
    const { cart, session, signOut } = useShop();
    const [open, setOpen] = useState(false);
    const location = useLocation();
    useEffect(() => setOpen(false), [location]);

    const count = cart?.lines.reduce((sum, line) => sum + line.quantity, 0) ?? 0;
    return (
        <header className="bg-ink text-white">
            <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-6 gap-y-3 px-4 py-3">
                <Link to="/" className="text-xl font-bold tracking-tight">Asp Core E-shop</Link>
                <button type="button" aria-expanded={open} aria-controls="categories" onClick={() => setOpen(!open)}
                    className="hover:underline">Categories</button>
                <Search />
                <nav aria-label="Account" className="ml-auto flex items-center gap-5">
                    {session
                        ? <>
                            <Link to="/account" className="hover:underline">Account</Link>
                            <button type="button" className="hover:underline" onClick={signOut}>Sign out</button>
                        </>
                        : <Link to="/sign-in" className="hover:underline">Sign in</Link>}
                    <Link to="/cart" aria-label={`Cart, ${count} ${count === 1 ? "item" : "items"}`} className="hover:underline">
                        Cart <span className="ml-1 rounded-full bg-label px-2 py-0.5 text-sm font-bold text-ink">{count}</span>
                    </Link>
                </nav>
            </div>
            {open && <CategoryPanel />}
        </header>
    );
}

function Search() {
    const navigate = useNavigate();
    const current = useSearchParams()[0].get("q") ?? "";
    return (
        <form role="search" className="order-last flex w-full sm:order-none sm:w-auto sm:max-w-md sm:flex-1"
            action={data => {
                const q = String(data.get("q")).trim();
                navigate(q ? `/?${new URLSearchParams({ q })}` : "/");
            }}>
            {/* The key makes the field follow the address, for example after going back. */}
            <input key={current} name="q" type="search" defaultValue={current} aria-label="Search products"
                placeholder="Search products" className="min-w-0 flex-1 rounded-l-md bg-white px-3 py-2 text-ink" />
            <button className="rounded-r-md bg-spruce px-4 font-medium hover:bg-spruce-dark">Search</button>
        </form>
    );
}

function CategoryPanel() {
    const { data, error, retry } = useApi<Category[]>("/categories");
    return (
        <nav id="categories" aria-label="Categories" className="border-b border-line bg-white text-ink">
            <div className="mx-auto grid max-w-6xl gap-8 px-4 py-6 sm:grid-cols-3">
                {error && <p>The categories could not be loaded. <button type="button" className="text-link" onClick={retry}>Try again</button></p>}
                {data?.map(group => (
                    <section key={group.id}>
                        <h2 className="mb-2">{group.title}</h2>
                        <Branch categories={group.children} />
                    </section>
                ))}
            </div>
        </nav>
    );
}

/** Products are on the lowest level, so only categories without children are links. */
function Branch({ categories }: { categories: Category[] }) {
    return (
        <ul className="space-y-1">
            {categories.map(({ id, title, children }) => (
                <li key={id}>
                    {children.length === 0
                        ? <Link to={`/category/${id}`} className="hover:underline">{title}</Link>
                        : <><span className="text-muted">{title}</span><div className="mb-2 pl-3"><Branch categories={children} /></div></>}
                </li>
            ))}
        </ul>
    );
}
