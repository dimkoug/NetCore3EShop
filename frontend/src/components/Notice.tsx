import { useEffect } from "react";
import { Link, useLocation } from "react-router";
import { useShop } from "../shop";

/** The last message about the cart. Disappears on the next page. */
export function Notice() {
    const { notice, setNotice } = useShop();
    const { pathname } = useLocation();
    useEffect(() => setNotice(null), [pathname, setNotice]);

    // The status element is always there: screen readers only announce changes inside an existing one.
    return (
        <div className="sticky top-0 z-10">
            <div role="status">
                {notice?.kind === "status" && (
                    <p className="border-b border-shelf bg-wall px-4 py-3 text-center">
                        {notice.text} {notice.toCart && <Link to="/cart" className="text-link">View cart</Link>}
                    </p>
                )}
            </div>
            {notice?.kind === "alert" && <p role="alert" className="bg-danger px-4 py-3 text-center text-white">{notice.text}</p>}
        </div>
    );
}
