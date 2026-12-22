import { money, type Priced } from "../api";

interface ProductSheetProps { product: Priced; picture?: string; alt?: string; large?: boolean }

/** The product on a sheet of paper with its price. On offer, the sheet is pink and torn off the roll. */
export function ProductSheet({ product: { price, offerPrice }, picture, alt = "", large = false }: ProductSheetProps) {
    const offer = offerPrice !== null;
    return (
        <div className={`flex flex-col text-paper-ink ${offer ? "torn bg-offer" : "bg-sheet"} ${large ? "h-112 sm:h-144" : "aspect-3/4 sm:aspect-4/5"}`}>
            <p className={`font-display font-extrabold ${large ? "px-6 pt-6 text-price-large sm:px-8 sm:pt-8" : "px-3 pt-3 text-price sm:px-4 sm:pt-4"}`}>
                {!offer ? money(price) : <>
                    <span>{money(offerPrice)}</span>{" "}
                    <s className="text-[0.55em] font-semibold"><span className="sr-only">instead of </span>{money(price)}</s>
                </>}
            </p>
            <img src={picture} alt={alt} loading={large ? undefined : "lazy"}
                className={`min-h-0 w-full flex-1 object-contain object-bottom ${large ? "p-6 pt-4 sm:p-10 sm:pt-4" : "p-3 sm:p-5"}`} />
        </div>
    );
}
