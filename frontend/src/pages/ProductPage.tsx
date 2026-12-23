import { useState } from "react";
import { money, useApi, type ProductDetails } from "../api";
import { deliveryNames } from "../components/CartOptions";
import { LoadError } from "../components/LoadError";
import { Page } from "../components/Page";
import { Path } from "../components/Path";
import { Discount, Price } from "../components/Price";
import { ProductRow } from "../components/ProductRow";
import { RecentlyViewed } from "../components/RecentlyViewed";
import { Reviews } from "../components/Reviews";
import { VariantChoice } from "../components/VariantChoice";
import { WishButton } from "../components/WishButton";
import { useShop } from "../shop";
import { Button, TextLink } from "../ui/Button";
import { Stars } from "../ui/Stars";
import { NotFoundPage } from "./NotFoundPage";

export function ProductPage({ id }: { id: number }) {
    const { data: product, error, retry } = useApi<ProductDetails>(`/products/${id}`);

    if (error?.status === 404) return <NotFoundPage />;
    if (error) return <LoadError retry={retry} />;
    if (!product) return <Page white>{null}</Page>;

    const { title, brand, description, features, price, offerPrice, rating } = product;
    return (
        <Page white>
            <title>{`${title} - Asp Core E-shop`}</title>
            <Path to={product.categoryId} />
            <div className="grid items-start gap-x-6 gap-y-5 md:grid-cols-2 lg:grid-cols-[minmax(0,1.25fr)_minmax(0,1.25fr)_16.5rem]">
                <Pictures pictures={product.pictures} title={title} />
                <div className="min-w-0">
                    <h1>{title}</h1>
                    {brand && <p className="mt-1">Brand: <TextLink alone to={`/products?${new URLSearchParams({ q: brand })}`}>{brand}</TextLink></p>}
                    {rating && (
                        <p className="mt-1">
                            <a href="#reviews" aria-label={`${rating.average} of 5 stars, ${reviewCount(rating.count)}`} className="inline-flex items-center gap-2 hover:underline">
                                <Stars value={rating.average} /> <span>{rating.average} ({reviewCount(rating.count)})</span>
                            </a>
                        </p>
                    )}
                    <div className="mt-3.5 border-y border-line py-3.5">
                        <div className="flex flex-wrap items-center gap-x-3 gap-y-1"><Discount product={product} className="text-lg!" /><Price product={product} large /></div>
                        {offerPrice !== null && <p className="mt-1 font-semibold text-good">{`You save ${money(price - offerPrice)}`}</p>}
                    </div>
                    {product.variants && <VariantChoice id={product.id} variants={product.variants} />}
                    {description && <p className="mt-3.5 max-w-prose wrap-break-word whitespace-pre-line">{description}</p>}
                    {features.length > 0 && (
                        <dl className="mt-3.5 grid grid-cols-[fit-content(45%)_minmax(0,1fr)] gap-x-7 gap-y-2.5">
                            {features.map(({ name, value }) => (
                                <div key={name + value} className="contents">
                                    <dt className="font-semibold wrap-break-word">{name}</dt><dd className="wrap-break-word">{value}</dd>
                                </div>
                            ))}
                        </dl>
                    )}
                </div>
                <BuyBox product={product} />
            </div>
            {product.related.length > 0 && <ProductRow title="Goes well with it" products={product.related} className="mt-5 px-0! sm:mt-9" />}
            {!!product.boughtTogether?.length && <ProductRow title="Often bought together" products={product.boughtTogether} className="mt-5 px-0! sm:mt-9" />}
            <Reviews key={id} productId={id} />
            <RecentlyViewed key={`viewed-${id}`} now={id} />
        </Page>
    );
}

const reviewCount = (count: number) => count === 1 ? "1 review" : `${count} reviews`;

function Pictures({ pictures, title }: { pictures: string[]; title: string }) {
    const [shown, setShown] = useState(0);
    return (
        <div className="flex min-w-0 flex-col-reverse gap-3 sm:flex-row sm:gap-6 md:row-span-2 lg:row-span-1">
            {pictures.length > 1 && (
                <div className="flex shrink-0 flex-wrap content-start gap-2 sm:w-14 sm:flex-col">
                    {pictures.map((address, i) => (
                        <button key={address} type="button" aria-label={`Show picture ${i + 1}`} aria-pressed={i === shown} onClick={() => setShown(i)}
                            className="rounded-md border-2 border-line bg-picture p-1 hover:border-control aria-pressed:border-action">
                            <img src={address} alt="" className="size-11 object-contain" />
                        </button>
                    ))}
                </div>
            )}
            <div className="min-w-0 flex-1 rounded-md bg-picture p-7.5">
                <img src={pictures[shown]} alt={title} className="h-65 w-full object-contain sm:h-95" />
            </div>
        </div>
    );
}

const quantities = Array.from({ length: 10 }, (_, i) => i + 1);

function BuyBox({ product }: { product: ProductDetails }) {
    const { addToCart } = useShop();
    const [quantity, setQuantity] = useState(1);
    return (
        <section aria-label="Buy" className="space-y-3 rounded-lg border border-line p-5">
            <p className="text-price-large font-bold tracking-[-0.02em] tabular-nums">{money(product.offerPrice ?? product.price)}</p>
            <ul className="text-muted">
                {product.deliveryOptions.map(({ method, cost }) => (
                    <li key={method}>{`${deliveryNames[method]} ${cost === 0 ? "for free" : money(cost)}`}</li>
                ))}
            </ul>
            {product.soldOut ? <p className="text-heading font-bold">Sold out</p> : <>
                {product.left && <p className="font-semibold text-warning">{`Only ${product.left} left`}</p>}
                <div className="flex items-center gap-3">
                    <label htmlFor="quantity">Quantity</label>
                    <select id="quantity" value={quantity} onChange={e => setQuantity(Number(e.target.value))}
                        className="min-h-10 rounded-md border border-control bg-panel px-2.5">
                        {quantities.slice(0, product.left ?? undefined).map(n => <option key={n}>{n}</option>)}
                    </select>
                </div>
                <Button type="button" variant="primary" className="w-full" onClick={() => addToCart(product, { quantity })}>Add to cart</Button>
            </>}
            <WishButton productId={product.id} />
            <p className="text-sm text-muted">Pay by bank transfer or cash on delivery</p>
        </section>
    );
}
