import type { ReactNode } from "react";

/** Instead of a list that has nothing in it: what is missing, and what to do about it. */
export function EmptyState({ title, action, children }: { title: string; action?: ReactNode; children?: ReactNode }) {
    return (
        <div className="bg-surface px-6 py-10 sm:px-10">
            <p className="font-display text-heading font-bold">{title}</p>
            {children && <div className="mt-2 max-w-prose">{children}</div>}
            {action && <div className="mt-6">{action}</div>}
        </div>
    );
}
