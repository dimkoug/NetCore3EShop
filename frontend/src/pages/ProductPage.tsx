import { useState } from "react";
import { useApi, type ProductDetails } from "../api";
import { LoadError } from "../components/LoadError";
import { Price } from "../components/Price";
import { Shelf } from "../components/Shelf";
import { useShop } from "../shop";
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
            <div className="grid gap-10 md:grid-cols-2">
                <div>
                    <div className="flex h-72 items-end justify-center border-b-10 border-shelf bg-wall px-6 pt-8 sm:h-96">
                        <img src={product.pictures[picture]} alt={product.title} className="h-full max-w-full object-contain object-bottom" />
                    </div>
                    <Price product={product} className="-mt-2.5 ml-5 inline-block px-4 py-3 text-3xl" />
                    {product.pictures.length > 1 && (
                        <div className="mt-4 flex flex-wrap gap-3">
                            {product.pictures.map((address, i) => (
                                <button key={address} type="button" aria-label={`Show picture ${i + 1}`} aria-pressed={i === picture}
                                    onClick={() => setPicture(i)} className="border-b-4 border-transparent bg-wall p-2 aria-pressed:border-spruce">
                                    <img src={address} alt="" className="size-14 object-contain" />
                                </button>
                            ))}
                        </div>
                    )}
                </div>
                <div>
                    <p className="text-muted">{product.brand}</p>
                    <h1>{product.title}</h1>
                    {product.description && <p className="mt-4 max-w-prose whitespace-pre-line">{product.description}</p>}
                    {product.features.length > 0 && (
                        <dl className="mt-6 grid grid-cols-[max-content_1fr] gap-x-6 gap-y-1">
                            {product.features.map(({ name, value }) => (
                                <div key={name + value} className="contents">
                                    <dt className="text-muted">{name}</dt><dd className="font-medium">{value}</dd>
                                </div>
                            ))}
                        </dl>
                    )}
                    <button type="button" className="button-primary mt-8" onClick={() => addToCart(product)}>Add to cart</button>
                </div>
            </div>
            {product.related.length > 0 && (
                <section className="mt-14">
                    <h2 className="mb-5">Goes well with it</h2>
                    <Shelf products={product.related} />
                </section>
            )}
        </>
    );
}
