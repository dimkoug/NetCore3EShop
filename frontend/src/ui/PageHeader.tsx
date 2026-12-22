import type { ReactNode } from "react";

/** The title of a page, with what can be done on it as a whole. */
export function PageHeader({ title, actions }: { title: string; actions?: ReactNode }) {
    return (
        <div className="mb-8 flex flex-wrap items-end justify-between gap-x-8 gap-y-4">
            <h1>{title}</h1>
            {actions && <div className="flex flex-wrap gap-3">{actions}</div>}
        </div>
    );
}
