import { useCallback, useEffect, useLayoutEffect, useRef, useState, type FormEvent } from "react";
import { Link, useLocation, useNavigate, useSearchParams } from "react-router";
import type { Category } from "../api";
import { isOwner, useShop } from "../shop";
import { CartIcon, DownIcon, SearchIcon } from "../ui/icons";
import { CategoryMenu } from "./CategoryMenu";

export function Header() {
    // Nothing leads away from an order that is being placed.
    const checkout = useLocation().pathname === "/checkout";
    return (
        <header className="on-header relative bg-header text-on-header">
            <div className="page-width flex flex-wrap items-center gap-x-4 gap-y-2.5 py-2.5 sm:gap-x-5.5">
                <Link to="/" className="mr-auto rounded-sm text-[1.375rem] leading-none font-extrabold tracking-[-0.035em] whitespace-nowrap sm:text-[1.6875rem] lg:mr-0">Asp Core E-shop</Link>
                {!checkout && <Search />}
                <div className="flex items-center gap-x-4 sm:gap-x-5.5 lg:ml-auto">
                    {!checkout && <AccountLinks />}
                    <CartLink />
                </div>
            </div>
            {!checkout && (
                <div className="bg-strip">
                    <div className="page-width flex items-center gap-x-5 sm:gap-x-6.5">
                        <CategoryMenu />
                        <Departments />
                        <More />
                    </div>
                </div>
            )}
        </header>
    );
}

const item = "flex min-h-11 flex-col justify-center rounded-sm text-left leading-tight font-bold whitespace-nowrap underline-offset-4 hover:underline";

function AccountLinks() {
    const { session, signOut } = useShop();
    const small = "max-w-32 truncate text-[0.8125rem] font-normal max-sm:hidden";
    if (!session) return <Link to="/sign-in" className={item}><span aria-hidden="true" className={small}>Hello,</span>Sign in</Link>;
    return <>
        {/* On a phone it is on the account page. */}
        {isOwner(session) && <Link to="/manage" className={`${item} max-sm:hidden`}>Manage shop</Link>}
        <Link to="/account" className={item}><span aria-hidden="true" className={small}>{`Hello, ${session.email.split("@")[0]}`}</span>Account</Link>
        {/* No room for it on a phone, where it is at the end of the account page. */}
        <button type="button" className={`${item} max-sm:hidden`} onClick={signOut}>Sign out</button>
    </>;
}

function CartLink() {
    const { cart } = useShop();
    const count = cart?.lines.reduce((sum, line) => sum + line.quantity, 0) ?? 0;
    return (
        <Link to="/cart" aria-label={`Cart, ${count} ${count === 1 ? "item" : "items"}`} className="flex min-h-11 items-center gap-1.5 rounded-sm font-bold underline-offset-4 hover:underline">
            <span className="relative">
                <CartIcon className="size-7.5" />
                <span className="absolute -top-2 -right-1.5 min-w-5 rounded-full bg-sun px-1.5 text-center text-[0.8125rem] leading-4.5 font-bold text-sun-ink tabular-nums">{count}</span>
            </span>
            <span className="mt-1.5 ml-1 max-sm:hidden">Cart</span>
        </Link>
    );
}

function Search() {
    const [params] = useSearchParams();
    const text = params.get("q") ?? "", department = params.get("category") ?? "";
    // The key makes both follow the address, for example after going back.
    return <SearchForm key={`${department} ${text}`} text={text} department={department} />;
}

function SearchForm({ text, department }: { text: string; department: string }) {
    const navigate = useNavigate();
    const { categories } = useShop();
    // Kept here and not only in the field, because the departments may arrive after it.
    const [category, setCategory] = useState(department);
    // One that was chosen without a text is not in the address, so the front page has to forget it.
    const { pathname } = useLocation();
    useEffect(() => {
        if (pathname === "/") setCategory(department);
    }, [pathname, department]);

    function search(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const form = new FormData(event.currentTarget);
        // As the list shows it: the address can name a department that does not exist.
        const q = String(form.get("q")).trim(), category = String(form.get("category") ?? "");
        if (!q) navigate(category ? `/category/${category}` : "/products");
        else navigate(`/products?${new URLSearchParams(category ? { q, category } : { q })}`);
    }
    return (
        <form role="search" onSubmit={search}
            className="flex h-11 w-full rounded-lg bg-panel text-ink max-lg:order-last focus-within:outline-3 focus-within:outline-offset-1 focus-within:outline-focus lg:w-auto lg:flex-1">
            <div className="relative flex shrink-0 rounded-l-lg bg-quiet">
                <select name="category" aria-label="Department" value={category} onChange={e => setCategory(e.target.value)}
                    className="max-w-28 min-w-0 appearance-none truncate rounded-l-lg pr-7.5 pl-3 field-sizing-content text-[0.9375rem]! outline-none focus-visible:bg-line sm:max-w-44">
                    <option value="" className="bg-panel">All</option>
                    {categories.data?.map(({ id, title }) => <option key={id} value={id} className="bg-panel">{title}</option>)}
                </select>
                <DownIcon className="pointer-events-none absolute top-1/2 right-2.5 size-4 -translate-y-1/2" />
            </div>
            <input name="q" type="search" defaultValue={text} aria-label="Search products" placeholder="Search products"
                className="min-w-0 flex-1 px-3.5 outline-none placeholder:text-muted" />
            <button aria-label="Search" className="on-sun grid w-13 shrink-0 place-items-center rounded-lg bg-sun text-sun-ink -outline-offset-4! hover:brightness-95"><SearchIcon className="size-5.5" /></button>
        </form>
    );
}

/** On smaller screens the departments need the room; the footer has these links too. */
function More() {
    return (
        <nav aria-label="More from the shop" className="shrink-0 max-lg:hidden">
            <ul className="flex gap-x-6.5">
                {[["/offers", "Offers"], ["/blog", "Blog"], ["/events", "Events"]].map(([to, title]) => (
                    <li key={to}><Link to={to!} className="flex h-10 items-center font-medium underline-offset-4 -outline-offset-3! hover:underline">{title}</Link></li>
                ))}
            </ul>
        </nav>
    );
}

/** What is directly below the departments. Shows as many as fit; a phone can move them sideways. */
function Departments() {
    const { categories } = useShop();
    const links = categories.data?.flatMap((top): Category[] => top.children.length ? top.children : [top]) ?? [];
    const list = useRef<HTMLUListElement>(null);
    // The others are in lines below the first, which are cut off. The keyboard must not get to them.
    const [fitting, setFitting] = useState(Infinity);
    const look = useCallback(() => {
        const items = [...list.current!.children] as HTMLElement[];
        const wrapped = items.findIndex(item => item.offsetTop > items[0]!.offsetTop);
        setFitting(wrapped < 0 ? Infinity : wrapped);
    }, []);
    useLayoutEffect(look, [look, categories.data]);
    useEffect(() => {
        window.addEventListener("resize", look);
        // The titles get another width when the font arrives.
        void document.fonts?.ready.then(() => { if (list.current) look(); });
        return () => window.removeEventListener("resize", look);
    }, [look]);
    return (
        <nav aria-label="Departments" className="-ml-1 min-w-0 flex-1 max-sm:overflow-x-auto max-sm:[scrollbar-width:none] sm:h-10 sm:overflow-hidden">
            <ul ref={list} className="flex gap-x-5 pl-1 sm:flex-wrap sm:gap-x-6.5">
                {links.map(({ id, title }, i) => (
                    <li key={id} inert={i >= fitting} className="shrink-0">
                        <Link to={`/category/${id}`} className="flex h-10 items-center font-medium whitespace-nowrap underline-offset-4 -outline-offset-3! hover:underline">{title}</Link>
                    </li>
                ))}
            </ul>
        </nav>
    );
}
