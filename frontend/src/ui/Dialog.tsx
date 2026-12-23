import { useId, useLayoutEffect, useReducer, useRef, type ReactNode, type SyntheticEvent } from "react";
import { Button } from "./Button";

function show(dialog: HTMLDialogElement) {
    dialog.showModal();
    // React's autoFocus does not work here: it runs while the dialog is still invisible.
    dialog.querySelector<HTMLElement>("[data-autofocus]")?.focus();
}

interface DialogProps { title: string; onClose: () => void; busy?: boolean; children: ReactNode }

/**
 * Is open as long as it is on the page; `onClose` asks to take it away. While `busy` it does not ask. The browser keeps the
 * focus inside and gives it back afterwards. The first focus goes to what is marked with `data-autofocus`, or to "Close".
 */
export function Dialog({ title, onClose, busy = false, children }: DialogProps) {
    const ref = useRef<HTMLDialogElement>(null);
    const heading = useId();
    const [, renderAgain] = useReducer((times: number) => times + 1, 0);
    useLayoutEffect(() => {
        const dialog = ref.current!;
        // Only close() gives the focus back; removing the element does not.
        return () => dialog.close();
    }, []);
    // After every rendering: a dialog that is still wanted is open, whatever the browser did.
    useLayoutEffect(() => {
        if (!ref.current!.open) show(ref.current!);
    });

    function onCancel(event: SyntheticEvent<HTMLDialogElement>) {
        // The window for choosing a file sends the same event from inside.
        if (event.target !== event.currentTarget) return;
        event.preventDefault();
        if (!busy) onClose();
    }

    // Reached when the browser closed it without asking: Chromium does for a second Escape, where it does not know `closedby`.
    function onClosed(event: SyntheticEvent<HTMLDialogElement>) {
        // The event comes late. If the dialog is open again by then, as in React's strict mode, it is about an earlier time.
        if (event.target !== event.currentTarget || event.currentTarget.open) return;
        if (!busy) onClose();
        renderAgain();
    }

    return (
        <dialog ref={ref} aria-labelledby={heading} closedby={busy ? "none" : "closerequest"} onCancel={onCancel} onClose={onClosed}
            className="m-auto w-[min(36rem,100vw-2rem)] rounded-lg border border-line bg-panel p-5 sm:p-6 text-ink shadow-over backdrop:bg-[rgb(5_8_20/0.6)]">
            <div className="mb-4 flex items-start justify-between gap-4">
                <h2 id={heading}>{title}</h2>
                <Button type="button" variant="quiet" className="-my-1.5 -mr-2" busy={busy} onClick={onClose}>Close</Button>
            </div>
            {children}
        </dialog>
    );
}
