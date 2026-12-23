import type { ReactNode } from "react";

/** What the customer can spend. Belongs in a `<dl>`. */
export function Balance({ name, children }: { name: string; children: ReactNode }) {
    return (
        <div className="min-w-0 rounded-sm bg-quiet/60 px-4 py-3">
            <dt className="text-sm text-muted">{name}</dt>
            <dd className="text-price-large font-bold tracking-[-0.02em] wrap-anywhere tabular-nums">{children}</dd>
        </div>
    );
}
