import { useEffect } from "react";
import { Link, useLocation } from "react-router";
import { useShop } from "../shop";

/** The last message about the cart. Disappears on the next page. */
export function Notice() {
    const { notice, setNotice } = useShop();
    const { pathname } = useLocation();
    useEffect(() => setNotice(null), [pathname, setNotice]);
    // Moves what was just used out from under the message; `scroll-padding` in styles.css leaves the room.
    useEffect(() => {
        if (notice) document.activeElement?.scrollIntoView?.({ block: "nearest" });
    }, [notice]);

    // The status element is always there: screen readers only announce changes inside an existing one. At the
    // bottom, where it hides neither the header nor the title and price.
    const strip = "px-4 py-3 text-center font-semibold";
    return (
        <div className="fixed inset-x-0 bottom-0 z-20">
            <div role="status">
                {notice?.kind === "status" && (
                    <p className={`${strip} bg-action text-action-ink`}>
                        {notice.text} {notice.toCart && <Link to="/cart" className="ml-2 underline underline-offset-4 outline-action-ink">View cart</Link>}
                    </p>
                )}
            </div>
            {notice?.kind === "alert" && <p role="alert" className={`${strip} bg-bad text-bad-ink`}>{notice.text}</p>}
        </div>
    );
}
