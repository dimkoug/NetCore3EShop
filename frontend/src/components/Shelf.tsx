import { Link } from "react-router";
import type { ProductSummary } from "../api";
import { useShop } from "../shop";
import { Price } from "./Price";

/** Products side by side on one shelf, with the price on the shelf edge as in a store. */
export function Shelf({ products }: { products: ProductSummary[] }) {
    const { addToCart } = useShop();
    return (
        <div className="grid grid-cols-2 gap-y-9 md:grid-cols-3">
            {products.map(product => (
                <article key={product.id} className="flex flex-col items-start">
                    <Link to={`/product/${product.id}`} tabIndex={-1} aria-hidden="true"
                        className="flex h-44 w-full items-end justify-center border-b-10 border-shelf bg-wall px-4 pt-6 sm:h-56">
                        <img src={product.picture} alt="" loading="lazy" className="h-full max-w-full object-contain object-bottom" />
                    </Link>
                    <Price product={product} className="-mt-2.5 ml-3 px-3 py-2 text-lg" />
                    <div className="flex flex-1 flex-col items-start pt-3 pr-3 pl-3">
                        <Link to={`/product/${product.id}`} className="font-semibold hover:underline">{product.title}</Link>
                        <p className="mb-3 text-sm text-muted">{product.brand}</p>
                        <button type="button" aria-label={`Add ${product.title} to cart`} onClick={() => addToCart(product)}
                            className="button mt-auto px-3 py-1 text-sm">Add to cart</button>
                    </div>
                </article>
            ))}
        </div>
    );
}
