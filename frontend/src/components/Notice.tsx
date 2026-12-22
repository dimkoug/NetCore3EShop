import { useEffect, useRef } from "react";
import { Link, useLocation } from "react-router";
import { useShop } from "../shop";

/** The last message about the cart. Disappears on the next page. */
export function Notice() {
    const { notice, setNotice } = useShop();
    const { pathname } = useLocation();
    useEffect(() => setNotice(null), [pathname, setNotice]);
    // Keeps the room it takes free when something is scrolled into view, first of all what was just used.
    const strip = useRef<HTMLDivElement>(null);
    useEffect(() => {
        if (!notice) return;
        const { style } = document.documentElement;
        style.scrollPaddingBottom = `${strip.current!.offsetHeight + 16}px`;
        document.activeElement?.scrollIntoView?.({ block: "nearest" });
        return () => { style.scrollPaddingBottom = ""; };
    }, [notice]);

    // The status element is always there: screen readers only announce changes inside an existing one. At the
    // bottom, where it hides neither the header nor the title and price.
    const look = "px-4 py-3 text-center font-semibold";
    return (
        <div ref={strip} className="fixed inset-x-0 bottom-0 z-20">
            <div role="status">
                {notice?.kind === "status" && (
                    <p className={`${look} bg-action text-action-ink`}>
                        {notice.text} {notice.toCart && <Link to="/cart" className="ml-2 underline underline-offset-4 outline-action-ink">View cart</Link>}
                    </p>
                )}
            </div>
            {notice?.kind === "alert" && <p role="alert" className={`${look} bg-bad text-bad-ink`}>{notice.text}</p>}
        </div>
    );
}
