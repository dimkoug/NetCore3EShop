import { Link } from "react-router";
import type { ProductSummary } from "../api";
import { useShop } from "../shop";
import { Button, ButtonLink } from "../ui/Button";
import { Discount, Price } from "./Price";

export function ProductCard({ product }: { product: ProductSummary }) {
    const { addToCart } = useShop();
    return (
        <article className="group relative flex h-full min-w-0 flex-col">
            <div className="relative mb-2.5 rounded-sm bg-picture p-3 sm:p-3.5">
                <img src={product.picture} alt="" loading="lazy" className="h-27.5 w-full object-contain sm:h-35" />
                <Discount product={product} className="absolute top-2 left-2" />
            </div>
            {/* The link covers the whole card; only the button lies above it. */}
            <Link to={`/product/${product.id}`}
                className="line-clamp-3 leading-tight font-semibold wrap-break-word after:absolute after:inset-0 group-hover:text-link">{product.title}</Link>
            <p className="truncate text-sm text-muted">{product.brand}</p>
            <div className="mt-auto pt-1 pb-2.5"><Price product={product} /></div>
            {product.hasVariants ? (
                <ButtonLink to={`/product/${product.id}`} variant="primary" className="relative w-full px-2!" aria-label={`Choose ${product.title}`}>Choose</ButtonLink>
            ) : product.soldOut ? <p className="grid min-h-control place-items-center rounded-md bg-quiet font-semibold text-muted">Sold out</p> : (
                <Button type="button" variant="primary" className="relative w-full px-2!" aria-label={`Add ${product.title} to cart`} onClick={() => addToCart(product)}>
                    Add to cart
                </Button>
            )}
        </article>
    );
}
