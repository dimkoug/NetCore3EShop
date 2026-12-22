import { useSearchParams } from "react-router";
import { ButtonLink } from "./Button";

/** Leads to the pages before and after, or back from beyond the last. Only `page` changes in the address. */
export function Pager({ page, totalPages }: { page: number; totalPages: number }) {
    const [params] = useSearchParams();

    function address(to: number) {
        const next = new URLSearchParams(params);
        next.set("page", String(to));
        return `?${next}`;
    }

    const look = "mt-10 flex flex-wrap items-center gap-x-5 gap-y-3";
    // For example after the last products of the last page were deleted.
    const last = Math.max(totalPages, 1);
    if (page > last) return (
        <nav aria-label="Pages" className={look}>
            <span>There is no page {page}.</span>
            <ButtonLink to={address(last)}>Last page</ButtonLink>
        </nav>
    );
    if (last === 1) return null;
    return (
        <nav aria-label="Pages" className={look}>
            {page > 1 && <ButtonLink to={address(page - 1)}>Previous</ButtonLink>}
            <span className="tabular-nums">Page {page} of {totalPages}</span>
            {page < totalPages && <ButtonLink to={address(page + 1)}>Next</ButtonLink>}
        </nav>
    );
}
