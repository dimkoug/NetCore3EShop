import { useId, type ReactNode } from "react";

interface PanelProps { title?: ReactNode; actions?: ReactNode; id?: string; className?: string; children: ReactNode }

/** A white sheet on the grey ground. With a title it is a part of the page of its own; `className` is for its place and layout. */
export function Panel({ title, actions, id, className = "", children }: PanelProps) {
    const heading = useId();
    return (
        <section id={id} aria-labelledby={title ? heading : undefined} className={`min-w-0 rounded-md bg-panel px-4 py-4 sm:px-5 sm:py-4.5 ${className}`}>
            {title && (
                <div className="mb-3 flex flex-wrap items-center justify-between gap-x-6 gap-y-1">
                    <h2 id={heading} className="min-w-0">{title}</h2>
                    {actions}
                </div>
            )}
            {children}
        </section>
    );
}
