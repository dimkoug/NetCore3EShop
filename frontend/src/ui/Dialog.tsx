import { useId, useLayoutEffect, useRef, type ReactNode } from "react";
import { Button } from "./Button";

/** Is open as long as it is on the page. The browser keeps the focus inside and gives it back afterwards. */
export function Dialog({ title, onClose, children }: { title: string; onClose: () => void; children: ReactNode }) {
    const ref = useRef<HTMLDialogElement>(null);
    const heading = useId();
    useLayoutEffect(() => {
        const dialog = ref.current!;
        dialog.showModal();
        // Only close() gives the focus back; removing the element does not.
        return () => dialog.close();
    }, []);

    return (
        // The event comes late. If the dialog is open again by then, as in React's strict mode, it is about an earlier time.
        <dialog ref={ref} aria-labelledby={heading} onClose={() => !ref.current?.open && onClose()}
            className="m-auto w-[min(36rem,100vw-2rem)] rounded-md border border-control bg-page p-6 text-ink shadow-over backdrop:bg-[rgb(5_8_20/0.6)]">
            <div className="mb-4 flex items-start justify-between gap-4">
                <h2 id={heading}>{title}</h2>
                <Button type="button" variant="quiet" className="-my-1.5 -mr-2" onClick={() => ref.current!.close()}>Close</Button>
            </div>
            {children}
        </dialog>
    );
}
