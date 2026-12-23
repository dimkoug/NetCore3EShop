import { useEffect, useRef, useState } from "react";
import { useLocation } from "react-router";

/** A button that opens a menu over the page. `menu` is for the element around both. */
export function useMenu() {
    const [open, setOpen] = useState(false);
    const menu = useRef<HTMLDivElement>(null);
    const button = useRef<HTMLButtonElement>(null);
    const location = useLocation();
    useEffect(() => setOpen(false), [location]);

    // It covers the page, so it has to go when the visitor turns to something else.
    useEffect(() => {
        if (!open) return;
        const leave = (event: Event) => {
            if (!menu.current!.contains(event.target as Node)) setOpen(false);
        };
        const escape = (event: KeyboardEvent) => {
            if (event.key !== "Escape") return;
            setOpen(false);
            button.current!.focus();
        };
        document.addEventListener("pointerdown", leave);
        document.addEventListener("focusin", leave);
        document.addEventListener("keydown", escape);
        return () => {
            document.removeEventListener("pointerdown", leave);
            document.removeEventListener("focusin", leave);
            document.removeEventListener("keydown", escape);
        };
    }, [open]);

    return { open, setOpen, menu, button };
}
