import type { ProductSummary } from "../api";
import { ProductCard } from "./ProductCard";

/** Two in a row on a phone, five at full width, four where something stands beside them. */
export function ProductGrid({ products, beside = false }: { products: ProductSummary[]; beside?: boolean }) {
    return (
        <div className={`grid grid-cols-2 gap-x-3 gap-y-6 sm:gap-x-4.5 sm:gap-y-7 md:grid-cols-4 ${beside ? "lg:grid-cols-3 xl:grid-cols-4" : "xl:grid-cols-5"}`}>
            {products.map(product => <ProductCard key={product.id} product={product} />)}
        </div>
    );
}
