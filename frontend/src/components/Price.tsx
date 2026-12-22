import { money, type Priced } from "../api";

/** The price, with the normal one crossed out while there is an offer. */
export function Price({ product: { price, offerPrice }, className }: { product: Priced; className: string }) {
    return (
        <p className={`price-label ${className}`}>
            {offerPrice === null ? money(price) : <>
                <span>{money(offerPrice)}</span>{" "}
                <s className="text-[.7em] font-medium"><span className="sr-only">instead of </span>{money(price)}</s>
            </>}
        </p>
    );
}
