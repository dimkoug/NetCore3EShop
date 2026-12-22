import { Link } from "react-router";
import { money } from "../api";
import { CartOptions } from "../components/CartOptions";
import { CartTotals } from "../components/CartTotals";
import { useShop } from "../shop";

export function CartPage() {
    const { cart, session, addToCart, removeOne } = useShop();
    if (!cart) return <title>Your cart - Asp Core E-shop</title>;

    const round = "size-8 rounded-full border border-field leading-none hover:border-spruce hover:text-spruce";
    return (
        <>
            <title>Your cart - Asp Core E-shop</title>
            <h1>Your cart</h1>
            {cart.lines.length === 0
                ? <><p className="my-6">Your cart is empty.</p><Link to="/" className="button-primary">Browse products</Link></>
                : <>
                    <ul className="my-6 divide-y divide-line border-y border-line">
                        {cart.lines.map(line => (
                            <li key={line.productId} className="flex flex-wrap items-center gap-x-6 gap-y-2 py-4">
                                <div className="min-w-48 flex-1">
                                    <Link to={`/product/${line.productId}`} className="font-semibold hover:underline">{line.title}</Link>
                                    <p className="text-sm text-muted">{money(line.price)} each</p>
                                </div>
                                <div className="flex items-center gap-3">
                                    <button type="button" className={round} aria-label={`One less ${line.title}`} onClick={() => removeOne(line.productId)}>−</button>
                                    <span className="min-w-6 text-center tabular-nums">{line.quantity}</span>
                                    <button type="button" className={round} aria-label={`One more ${line.title}`}
                                        onClick={() => addToCart({ id: line.productId, title: line.title }, true)}>+</button>
                                </div>
                                <p className="ml-auto w-28 text-right font-semibold tabular-nums">{money(line.subtotal)}</p>
                            </li>
                        ))}
                    </ul>
                    <div className="flex flex-col justify-between gap-10 md:flex-row">
                        <CartOptions cart={cart} />
                        <div className="flex w-full max-w-sm flex-col items-end gap-4">
                            <CartTotals cart={cart} />
                            <Link to="/checkout" className="button-primary">Check out</Link>
                            {!session && (
                                <p className="text-right text-muted">
                                    <Link to="/sign-in" state={{ from: "/cart" }} className="text-link">Sign in</Link> to see offers for your account.
                                </p>
                            )}
                        </div>
                    </div>
                </>}
        </>
    );
}
