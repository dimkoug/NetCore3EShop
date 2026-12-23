import { Link, Navigate, useLocation } from "react-router";
import { money, useApi, type Banner, type Department, type Home, type ProductSummary, type Token } from "../api";
import { Banners } from "../components/Banners";
import { Balance } from "../components/Balance";
import { LoadError } from "../components/LoadError";
import { ProductRow } from "../components/ProductRow";
import { useAccount, useShop } from "../shop";
import { ButtonLink, TextLink } from "../ui/Button";
import { CheckIcon } from "../ui/icons";
import { Panel } from "../ui/Panel";

/** Until there was a front page, its address was that of the list. */
export function HomePage() {
    const { search } = useLocation();
    const params = new URLSearchParams(search);
    if (["q", "attribute", "page"].some(name => params.has(name))) return <Navigate to={{ pathname: "/products", search }} replace />;
    return <FrontPage />;
}

function FrontPage() {
    const { data, error, retry } = useApi<Home>("/home");
    const banners = useApi<Banner[]>("/banners?location=TOP");
    if (error) return <LoadError retry={retry} />;
    // Waits for the banners too, or they would push the products down. Without them the page is still of use.
    if (!data || banners.loading) return <title>Asp Core E-shop</title>;

    const { offers, featured } = data;
    // Few offers would leave half a row empty, so the featured products stand beside them.
    const together = offers.length > 0 && offers.length <= 3 && featured.length > 0;
    const allProducts = <TextLink alone to="/products">See all products</TextLink>;
    return (
        <>
            <title>Asp Core E-shop</title>
            {offers.length > 0 ? <Hero offers={offers.slice(0, 2)} /> : <h1 className="sr-only">Asp Core E-shop</h1>}
            <div className={`page-width relative space-y-2.5 pb-9 sm:space-y-4.5 ${offers.length > 0 ? "-mt-13 sm:-mt-40" : "pt-2.5 sm:pt-5"}`}>
                <Panels departments={data.departments} />
                <Banners banners={banners.data ?? []} />
                <div className={`space-y-2.5 sm:space-y-4.5 ${together ? "xl:flex xl:gap-4.5 xl:space-y-0" : ""}`}>
                    {offers.length > 0 && (
                        <ProductRow id="offers" title="On offer" products={offers} shown={together ? offers.length : inRow(offers)}
                            className={`scroll-mt-4 ${together ? beside[offers.length] : ""}`} />
                    )}
                    {featured.length > 0 && (
                        <ProductRow title="Featured products" products={featured} shown={together ? 6 - offers.length : inRow(featured)} more={allProducts}
                            className={together ? beside[6 - offers.length] : ""} />
                    )}
                </div>
            </div>
        </>
    );
}

/** Four or five products become a little larger, so that they still fill the row. */
const inRow = (products: ProductSummary[]) => Math.min(6, Math.max(4, products.length));

/** Two panels that share six cards of equal width: each starts with its padding and gaps and grows with its cards. */
const beside: Record<number, string> = {
    1: "xl:flex-[1_1_2.5rem]", 2: "xl:flex-[2_1_3.625rem]", 3: "xl:flex-[3_1_4.75rem]", 4: "xl:flex-[4_1_5.875rem]", 5: "xl:flex-[5_1_7rem]",
};

function Hero({ offers }: { offers: ProductSummary[] }) {
    const savings = offers.map(p => p.price - p.offerPrice!);
    const [least, most] = [Math.min(...savings), Math.max(...savings)].map(euros);
    const [first, second] = offers;
    const what = !second ? first!.title : first!.brand && first!.brand === second.brand ? `two ${first!.brand} products` : "two products";
    return (
        <section className="on-sun bg-sun text-sun-ink">
            <div className="page-width grid gap-x-8 gap-y-4 px-4! pt-5.5 pb-16 sm:grid-cols-[minmax(0,1fr)_minmax(0,1.1fr)] sm:px-12! sm:pt-11 sm:pb-47">
                <div className="min-w-0">
                    <h1 className="text-hero font-extrabold tracking-[-0.035em]">{least === most ? least : `${least} to ${most}`} off <span className="sm:block">{what}</span></h1>
                    <ul className="mt-3 mb-4 space-y-1 text-base sm:mb-5 sm:text-lg">
                        {offers.map(product => (
                            <li key={product.id}>
                                <Link to={`/product/${product.id}`} className="group wrap-break-word">
                                    <span className="underline decoration-sun-ink/40 underline-offset-4 group-hover:decoration-sun-ink">{product.title}</span>{" "}
                                    <strong className="tabular-nums">{money(product.offerPrice!)}</strong>{" "}
                                    <span className="sr-only">instead of</span>{" "}
                                    <s className="text-[0.8em] tabular-nums">{money(product.price)}</s>
                                </Link>
                            </li>
                        ))}
                    </ul>
                    <a href="#offers" className="inline-flex min-h-control items-center rounded-md bg-sun-ink px-5.5 font-semibold text-on-header hover:bg-header">See the offers</a>
                </div>
                {/* The names beside it are the links for the keyboard and for screen readers. */}
                <div className="flex items-end justify-center gap-6 sm:gap-10">
                    {offers.map(product => (
                        <Link key={product.id} to={`/product/${product.id}`} tabIndex={-1} aria-hidden="true" className="min-w-0 flex-1 sm:max-w-60">
                            <img src={product.picture} alt="" className="h-32 w-full object-contain object-bottom sm:h-60" />
                        </Link>
                    ))}
                </div>
            </div>
        </section>
    );
}

const euros = (amount: number) => money(amount).replace(/\.00$/, "");

const grids: Record<number, string> = {
    1: "", 2: "sm:grid-cols-2", 3: "sm:grid-cols-2 lg:grid-cols-3", 4: "sm:grid-cols-2 xl:grid-cols-4",
};

/** Only as many departments as make full rows, with the account at the end of the first. The menu has them all. */
function Panels({ departments }: { departments: Department[] }) {
    const { token } = useShop();
    const count = departments.length >= 7 ? 7 : departments.length >= 5 ? 5 : Math.min(departments.length, 3);
    const columns = count === 5 ? 3 : Math.min(count + 1, 4);
    const panels = departments.slice(0, count).map(department => <DepartmentPanel key={department.id} department={department} />);
    return (
        <div className={`grid gap-2.5 sm:gap-4.5 ${grids[columns]}`}>
            {panels.slice(0, columns - 1)}
            {token ? <CustomerPanel token={token} /> : <VisitorPanel />}
            {panels.slice(columns - 1)}
        </div>
    );
}

/** Up to four categories. Fewer get wider pictures, so that all panels are filled to the same height. */
function DepartmentPanel({ department: { id, title, categories } }: { department: Department }) {
    return (
        <Panel title={title} className="flex flex-col">
            <ul className="mb-3.5 grid flex-1 auto-rows-fr grid-cols-2 gap-3">
                {categories.map((category, i) => (
                    <li key={category.id} className={categories.length < 3 || (categories.length === 3 && i === 0) ? "col-span-2" : ""}>
                        <Link to={`/category/${category.id}`} className="group flex h-full flex-col text-sm">
                            <span className="mb-1 flex min-h-26 flex-1 rounded-sm bg-picture p-2">
                                <img src={category.picture} alt="" className="h-0 min-h-full w-full object-contain" />
                            </span>
                            <span className="truncate group-hover:text-link group-hover:underline">{category.title}</span>
                        </Link>
                    </li>
                ))}
            </ul>
            <p><TextLink alone to={`/category/${id}`}>See all in {title}</TextLink></p>
        </Panel>
    );
}

function VisitorPanel() {
    return (
        <Panel title="Sign in for more" className="flex flex-col">
            <ul className="mb-5 space-y-2.5">
                {["1 point for every euro you spend on products", "Pay for offers with your points", "Use the credit you have earned", "The same cart on all your devices"].map(text => (
                    <li key={text} className="flex gap-2.5"><CheckIcon className="mt-0.5 size-4.5 text-good" />{text}</li>
                ))}
            </ul>
            <div className="mt-auto">
                <ButtonLink to="/sign-in" variant="primary" className="w-full">Sign in to your account</ButtonLink>
                <p className="mt-3">New here? <TextLink to="/register">Create an account</TextLink></p>
            </div>
        </Panel>
    );
}

function CustomerPanel({ token }: { token: Token }) {
    const { data } = useAccount(token);
    return (
        <Panel title="Your points and credit" className="flex flex-col">
            {data && (
                <dl className="mb-4 grid grid-cols-2 gap-3 xl:grid-cols-1">
                    <Balance name="Points">{data.points}</Balance>
                    <Balance name="Credit">{money(data.credit)}</Balance>
                </dl>
            )}
            <p className="mb-4 text-muted">Use both in your cart. You get 1 point for every euro you spend on products.</p>
            <ButtonLink to="/account" variant="primary" className="mt-auto w-full">See your benefits</ButtonLink>
        </Panel>
    );
}
