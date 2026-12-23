import type { ReactNode } from "react";

/** Instead of a list that has nothing in it: what is missing, and what to do about it. */
export function EmptyState({ title, action, children }: { title: string; action?: ReactNode; children?: ReactNode }) {
    return (
        <div className="rounded-md bg-panel px-5 py-10 text-center sm:py-14">
            <p className="text-heading font-bold">{title}</p>
            {children && <div className="mx-auto mt-2 max-w-prose text-muted">{children}</div>}
            {action && <div className="mt-6">{action}</div>}
        </div>
    );
}
