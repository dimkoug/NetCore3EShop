import { Link } from "react-router";
import { money } from "../api";
import { CartOptions } from "../components/CartOptions";
import { CartTotals } from "../components/CartTotals";
import { useShop } from "../shop";
import { ButtonLink, TextLink } from "../ui/Button";
import { EmptyState } from "../ui/EmptyState";
import { PageHeader } from "../ui/PageHeader";

export function CartPage() {
    const { cart, session, addToCart, removeOne } = useShop();
    if (!cart) return <title>Your cart - Asp Core E-shop</title>;

    const step = "size-11 rounded-md text-xl leading-none hover:bg-surface";
    return (
        <>
            <title>Your cart - Asp Core E-shop</title>
            <PageHeader title="Your cart" />
            {cart.lines.length === 0
                ? <EmptyState title="Your cart is empty." action={<ButtonLink to="/" variant="primary">Browse products</ButtonLink>} />
                : (
                    <div className="grid items-start gap-x-14 gap-y-10 lg:grid-cols-[1fr_22rem]">
                        <div className="min-w-0">
                            <ul className="mb-10 divide-y divide-line border-y border-line">
                                {cart.lines.map(line => (
                                    <li key={line.productId} className="flex flex-wrap items-center gap-x-6 gap-y-2 py-4">
                                        <div className="min-w-48 flex-1">
                                            <Link to={`/product/${line.productId}`} className="text-lg leading-tight font-bold wrap-break-word hover:underline">{line.title}</Link>
                                            <p className="text-muted">{money(line.price)} each</p>
                                        </div>
                                        <div className="flex items-center rounded-md border border-control">
                                            <button type="button" className={step} aria-label={`One less ${line.title}`} onClick={() => removeOne(line.productId)}>−</button>
                                            <span className="min-w-7 text-center font-semibold tabular-nums">{line.quantity}</span>
                                            <button type="button" className={step} aria-label={`One more ${line.title}`}
                                                onClick={() => addToCart({ id: line.productId, title: line.title }, true)}>+</button>
                                        </div>
                                        <p className="ml-auto w-28 text-right text-lg font-bold tabular-nums">{money(line.subtotal)}</p>
                                    </li>
                                ))}
                            </ul>
                            <CartOptions cart={cart} />
                        </div>
                        <div className="space-y-5 bg-surface p-6 lg:sticky lg:top-6">
                            <CartTotals cart={cart} />
                            <ButtonLink to="/checkout" variant="primary" className="w-full">Check out</ButtonLink>
                            {!session && (
                                <p className="text-muted">
                                    <TextLink to="/sign-in" state={{ from: "/cart" }}>Sign in</TextLink> to see offers for your account.
                                </p>
                            )}
                        </div>
                    </div>
                )}
        </>
    );
}
