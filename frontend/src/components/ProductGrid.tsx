import { Link } from "react-router";
import type { ProductSummary } from "../api";
import { useShop } from "../shop";
import { Button } from "../ui/Button";
import { ProductSheet } from "./ProductSheet";

export function ProductGrid({ products }: { products: ProductSummary[] }) {
    const { addToCart } = useShop();
    return (
        <div className="grid grid-cols-2 gap-x-4 gap-y-10 sm:gap-x-6 md:grid-cols-3">
            {products.map(product => (
                <article key={product.id} className="relative flex min-w-0 flex-col items-start">
                    <div className="mb-3 w-full"><ProductSheet product={product} picture={product.picture} /></div>
                    {/* The link covers the whole card; only the button lies above it. */}
                    <Link to={`/product/${product.id}`}
                        className="max-w-full text-lg leading-tight font-bold wrap-break-word after:absolute after:inset-0 hover:underline">{product.title}</Link>
                    <p className="mt-0.5 mb-3 text-muted">{product.brand}</p>
                    <Button type="button" className="relative mt-auto" aria-label={`Add ${product.title} to cart`} onClick={() => addToCart(product)}>
                        Add to cart
                    </Button>
                </article>
            ))}
        </div>
    );
}
