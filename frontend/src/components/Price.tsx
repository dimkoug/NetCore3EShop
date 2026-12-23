import { money, type Priced } from "../api";

/** What everyone pays now, and beside it the normal price if that is higher. */
export function Price({ product: { price, offerPrice }, large = false }: { product: Priced; large?: boolean }) {
    const size = large ? "text-price-large tracking-[-0.02em]" : "text-price";
    if (offerPrice === null) return <p className={`font-bold tabular-nums ${size}`}>{money(price)}</p>;
    return (
        <p className="tabular-nums">
            <span className={`font-bold text-sale ${size}`}>{money(offerPrice)}</span>{" "}
            <span className="sr-only">instead of</span>{" "}
            <s className={`text-muted ${large ? "text-base" : "text-sm"}`}>{money(price)}</s>
        </p>
    );
}

/** The saving in whole percent, rounded down so that it never promises too much. Nothing below 1%. */
export function Discount({ product: { price, offerPrice }, className = "" }: { product: Priced; className?: string }) {
    if (offerPrice === null) return null;
    // In cents, because 0.1 + 0.2 is not 0.3.
    const [before, now] = [Math.round(price * 100), Math.round(offerPrice * 100)];
    const percent = Math.floor((before - now) * 100 / before);
    return percent < 1 ? null : <span className={`rounded-sm bg-badge px-2 py-0.5 text-sm font-bold text-badge-ink tabular-nums ${className}`}>{`−${percent}%`}</span>;
}
