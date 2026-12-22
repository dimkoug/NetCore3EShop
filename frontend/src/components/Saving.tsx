import type { ReactNode } from "react";

/** Marks what the customer saves with the pink paper of the offers. */
export function Saving({ children }: { children: ReactNode }) {
    return <span className="bg-offer box-decoration-clone px-1.5 py-0.5 text-paper-ink">{children}</span>;
}
