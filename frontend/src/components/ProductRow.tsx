import { useCallback, useEffect, useRef, useState, type ReactNode } from "react";
import type { ProductSummary } from "../api";
import { BackIcon, OnIcon } from "../ui/icons";
import { Panel } from "../ui/Panel";
import { ProductCard } from "./ProductCard";

/** Where a strip stands that can be moved sideways, and how to move it by what is visible. */
function useSideways() {
    const strip = useRef<HTMLUListElement>(null);
    const [place, setPlace] = useState({ fits: true, start: true, end: true });
    const look = useCallback(() => {
        const { scrollLeft, scrollWidth, clientWidth } = strip.current!;
        // Browsers stop at fractions of a pixel.
        setPlace({ fits: scrollWidth <= clientWidth + 1, start: scrollLeft <= 1, end: scrollLeft + clientWidth >= scrollWidth - 1 });
    }, []);
    useEffect(() => {
        look();
        window.addEventListener("resize", look);
        return () => window.removeEventListener("resize", look);
    }, [look]);
    return { strip, place, look, move: (direction: 1 | -1) => strip.current!.scrollBy({ left: direction * strip.current!.clientWidth }) };
}

interface ProductRowProps { title: string; products: ProductSummary[]; id?: string; shown?: number; more?: ReactNode; className?: string }

/** One line of products that moves sideways, by touch or with buttons. `shown` is how many fit beside each other at 1280 px. */
export function ProductRow({ title, products, id, shown = 6, more, className }: ProductRowProps) {
    const { strip, place, look, move } = useSideways();
    // At the ends they stay, so that the focus is not lost.
    const button = "grid size-9 place-items-center rounded-full border border-control hover:border-ink hover:bg-quiet aria-disabled:cursor-default aria-disabled:opacity-40 max-sm:hidden";
    return (
        <Panel title={title} id={id} className={className} actions={
            <div className="flex items-center gap-2">
                {more}
                {!place.fits && <>
                    <button type="button" className={`ml-2 ${button}`} aria-label="Previous products" aria-disabled={place.start || undefined}
                        onClick={() => { if (!place.start) move(-1); }}><BackIcon className="size-5" /></button>
                    <button type="button" className={button} aria-label="Next products" aria-disabled={place.end || undefined}
                        onClick={() => { if (!place.end) move(1); }}><OnIcon className="size-5" /></button>
                </>}
            </div>
        }>
            {/* The room around it is for the focus rings, which would be cut off. */}
            <ul ref={strip} onScroll={look} style={{ "--shown": shown } as React.CSSProperties}
                className="-m-1.5 flex snap-x scroll-px-1.5 gap-3 overflow-x-auto overscroll-x-contain p-1.5 [scrollbar-width:none] motion-safe:scroll-smooth sm:gap-4.5">
                {products.map(product => (
                    <li key={product.id} className="w-37.5 shrink-0 snap-start sm:w-44 xl:w-[calc((100%-(var(--shown)-1)*1.125rem)/var(--shown))]">
                        <ProductCard product={product} />
                    </li>
                ))}
            </ul>
        </Panel>
    );
}
