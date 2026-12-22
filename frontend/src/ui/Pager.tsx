import { useSearchParams } from "react-router";
import { ButtonLink } from "./Button";

/** Leads to the pages before and after. Only `page` changes; search and filters in the address stay. */
export function Pager({ page, totalPages }: { page: number; totalPages: number }) {
    const [params] = useSearchParams();
    if (totalPages <= 1) return null;

    function address(to: number) {
        const next = new URLSearchParams(params);
        next.set("page", String(to));
        return `?${next}`;
    }

    return (
        <nav aria-label="Pages" className="mt-10 flex flex-wrap items-center gap-x-5 gap-y-3">
            {page > 1 && <ButtonLink to={address(page - 1)}>Previous</ButtonLink>}
            <span className="tabular-nums">Page {page} of {totalPages}</span>
            {page < totalPages && <ButtonLink to={address(page + 1)}>Next</ButtonLink>}
        </nav>
    );
}
