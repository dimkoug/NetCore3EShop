import { Link } from "react-router";
import { money, type CartLine } from "../api";
import { CartOptions } from "../components/CartOptions";
import { CartTotals } from "../components/CartTotals";
import { Page } from "../components/Page";
import { useShop } from "../shop";
import { Button, ButtonLink, TextLink } from "../ui/Button";
import { EmptyState } from "../ui/EmptyState";
import { PageHeader } from "../ui/PageHeader";
import { Panel } from "../ui/Panel";

export function CartPage() {
    const { cart, session } = useShop();
    return (
        <Page>
            <title>Your cart - Asp Core E-shop</title>
            <PageHeader title="Your cart" />
            {cart && (cart.lines.length === 0
                ? (
                    <EmptyState title="Your cart is empty." action={<ButtonLink to="/products" variant="primary">Browse products</ButtonLink>}>
                        {!session && <>If you have an account, <TextLink to="/sign-in" state={{ from: "/cart" }}>sign in</TextLink> to see what you saved in it.</>}
                    </EmptyState>
                )
                : (
                    <div className="grid items-start gap-2.5 sm:gap-4.5 lg:grid-cols-[minmax(0,1fr)_21rem]">
                        <Panel className="py-1!">
                            <ul className="divide-y divide-line">
                                {cart.lines.map(line => <Line key={line.productId} line={line} picture={cart.pictures[line.productId]} />)}
                            </ul>
                        </Panel>
                        <Panel title="Total" className="lg:sticky lg:top-4 lg:row-span-2">
                            <CartTotals cart={cart} />
                            <ButtonLink to="/checkout" variant="primary" className="mt-4 w-full">Check out</ButtonLink>
                            {!session && (
                                <p className="mt-3 text-muted">
                                    <TextLink to="/sign-in" state={{ from: "/cart" }}>Sign in</TextLink> to see offers for your account.
                                </p>
                            )}
                        </Panel>
                        <Panel><CartOptions cart={cart} /></Panel>
                    </div>
                ))}
        </Page>
    );
}

function Line({ line, picture }: { line: CartLine; picture?: string }) {
    const { productId, title, price, quantity, subtotal, left } = line;
    const { addToCart, remove, saveForLater, session } = useShop();
    const step = "size-10 rounded-md text-xl leading-none hover:bg-quiet";
    return (
        <li className="flex gap-3.5 py-3.5 sm:gap-5">
            <span className="self-start rounded-sm bg-picture p-2"><img src={picture} alt="" className="size-19 object-contain sm:size-24" /></span>
            <div className="flex min-w-0 flex-1 flex-col gap-y-2 sm:flex-row sm:gap-x-6">
                <div className="min-w-0 flex-1">
                    <Link to={`/product/${productId}`} className="text-base leading-tight font-semibold wrap-break-word hover:text-link hover:underline">{title}</Link>
                    <p className="text-sm text-muted">{money(price)} each</p>
                    {typeof left === "number" && (
                        <p className="mt-1 font-semibold text-bad">{left === 0 ? "Sold out. Remove it to order the rest." : `Only ${left} left. Take some away to order the rest.`}</p>
                    )}
                </div>
                <div className="flex flex-wrap items-center gap-x-3 gap-y-1 self-start">
                    <div className="flex items-center rounded-md border border-control">
                        <button type="button" className={step} aria-label={`One less ${title}`} onClick={() => remove(productId)}>−</button>
                        <span className="min-w-6 text-center font-semibold tabular-nums">{quantity}</span>
                        <button type="button" className={step} aria-label={`One more ${title}`} onClick={() => addToCart({ id: productId, title }, { quiet: true })}>+</button>
                    </div>
                    <Button type="button" variant="quiet" aria-label={`Remove ${title}`} onClick={() => remove(productId, quantity)}>Remove</Button>
                    {session && <Button type="button" variant="quiet" aria-label={`Save ${title} for later`} onClick={() => saveForLater(line)}>Save for later</Button>}
                </div>
                <p className="text-price font-bold tabular-nums sm:w-28 sm:pt-1 sm:text-right">{money(subtotal)}</p>
            </div>
        </li>
    );
}
