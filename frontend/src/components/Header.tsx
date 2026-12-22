import { Link, useNavigate, useSearchParams } from "react-router";
import { useShop } from "../shop";
import { CategoryMenu } from "./CategoryMenu";

export function Header() {
    const { cart, session, signOut } = useShop();
    const count = cart?.lines.reduce((sum, line) => sum + line.quantity, 0) ?? 0;
    const item = "flex min-h-control items-center font-semibold hover:underline underline-offset-4";
    return (
        <header className="relative">
            <div className="mx-auto flex max-w-7xl flex-wrap items-center gap-x-3 gap-y-2 px-4 pt-3 pb-4 sm:gap-x-6 sm:px-8 sm:pt-5">
                <Link to="/" className="mr-auto font-display text-2xl leading-none font-extrabold min-[26rem]:text-3xl sm:text-4xl lg:mr-0">Asp Core E-shop</Link>
                <nav aria-label="Account" className="flex items-center gap-x-3 sm:gap-x-6 lg:order-last">
                    {session
                        ? <>
                            <Link to="/account" className={item}>Account</Link>
                            <button type="button" className={item} onClick={signOut}>Sign out</button>
                        </>
                        : <Link to="/sign-in" className={item}>Sign in</Link>}
                    <Link to="/cart" aria-label={`Cart, ${count} ${count === 1 ? "item" : "items"}`} className={item}>
                        Cart<span className="ml-1.5 min-w-7 rounded-full bg-action px-2 text-center text-action-ink tabular-nums">{count}</span>
                    </Link>
                </nav>
                <div className="flex w-full gap-2 lg:w-auto lg:flex-1">
                    <CategoryMenu />
                    <Search />
                </div>
            </div>
        </header>
    );
}

function Search() {
    const navigate = useNavigate();
    const current = useSearchParams()[0].get("q") ?? "";
    return (
        <form role="search" className="relative min-w-0 flex-1"
            action={data => {
                const q = String(data.get("q")).trim();
                navigate(q ? `/?${new URLSearchParams({ q })}` : "/");
            }}>
            {/* The key makes the field follow the address, for example after going back. */}
            <input key={current} name="q" type="search" defaultValue={current} aria-label="Search products" placeholder="Search products"
                className="h-control w-full rounded-md border border-control bg-page pr-12 pl-3 placeholder:text-muted" />
            <button aria-label="Search" className="absolute inset-y-0 right-0 grid w-11 place-items-center rounded-md hover:bg-surface">
                <svg viewBox="0 0 20 20" aria-hidden="true" className="w-5 fill-none stroke-current stroke-2"><circle cx="8.5" cy="8.5" r="6" /><path d="m13 13 5 5" /></svg>
            </button>
        </form>
    );
}
