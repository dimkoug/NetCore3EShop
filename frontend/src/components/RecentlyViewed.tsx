import { useEffect, useState } from "react";
import { useApi, type ProductSummary } from "../api";
import { recent, remember } from "../recent";
import { ProductRow } from "./ProductRow";

/** What was looked at before this product, which is remembered for the next page. */
export function RecentlyViewed({ now }: { now: number }) {
    const [ids] = useState(() => recent().filter(id => id !== now));
    useEffect(() => remember(now), [now]);
    return ids.length > 0 && <Row ids={ids} />;
}

function Row({ ids }: { ids: number[] }) {
    const { data } = useApi<ProductSummary[]>(`/products/by-id?${ids.map(id => `ids=${id}`).join("&")}`);
    return data && data.length > 0 && <ProductRow title="Recently viewed" products={data} className="mt-5 px-0! sm:mt-9" />;
}
