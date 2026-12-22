import { useState } from "react";
import { useApi, type ProductDetails } from "../api";
import { LoadError } from "../components/LoadError";
import { ProductGrid } from "../components/ProductGrid";
import { ProductSheet } from "../components/ProductSheet";
import { useShop } from "../shop";
import { Button } from "../ui/Button";
import { NotFoundPage } from "./NotFoundPage";

export function ProductPage({ id }: { id: number }) {
    const { data: product, error, retry } = useApi<ProductDetails>(`/products/${id}`);
    const { addToCart } = useShop();
    const [picture, setPicture] = useState(0);

    if (error?.status === 404) return <NotFoundPage />;
    if (error) return <LoadError retry={retry} />;
    if (!product) return null;

    return (
        <>
            <title>{`${product.title} - Asp Core E-shop`}</title>
            <div className="grid gap-x-14 gap-y-6 md:grid-cols-[7fr_5fr]">
                <div className="min-w-0">
                    <ProductSheet product={product} picture={product.pictures[picture]} alt={product.title} large />
                    {product.pictures.length > 1 && (
                        <div className="mt-4 flex flex-wrap gap-3">
                            {product.pictures.map((address, i) => (
                                <button key={address} type="button" aria-label={`Show picture ${i + 1}`} aria-pressed={i === picture}
                                    onClick={() => setPicture(i)} className="border-b-4 border-transparent bg-sheet p-2 aria-pressed:border-action">
                                    <img src={address} alt="" className="size-16 object-contain" />
                                </button>
                            ))}
                        </div>
                    )}
                </div>
                <div className="min-w-0">
                    <h1>{product.title}</h1>
                    <p className="mt-2 text-lg text-muted">{product.brand}</p>
                    {product.description && <p className="mt-6 max-w-prose text-lg wrap-break-word whitespace-pre-line">{product.description}</p>}
                    <Button type="button" variant="primary" className="mt-8 w-full text-lg sm:w-auto sm:px-10" onClick={() => addToCart(product)}>Add to cart</Button>
                    {product.features.length > 0 && (
                        <dl className="mt-10 divide-y divide-line border-y border-line">
                            {product.features.map(({ name, value }) => (
                                <div key={name + value} className="flex justify-between gap-6 py-2">
                                    <dt className="text-muted">{name}</dt><dd className="min-w-0 text-right font-semibold wrap-break-word">{value}</dd>
                                </div>
                            ))}
                        </dl>
                    )}
                </div>
            </div>
            {product.related.length > 0 && (
                <section className="mt-16">
                    <h2 className="mb-5">Goes well with it</h2>
                    <ProductGrid products={product.related} />
                </section>
            )}
        </>
    );
}
