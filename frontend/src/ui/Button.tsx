import type { ButtonHTMLAttributes } from "react";
import { Link, type LinkProps } from "react-router";

export type Variant = "primary" | "secondary" | "quiet" | "danger";

const looks: Record<Variant, string> = {
    primary: "bg-action px-5 text-action-ink hover:bg-action-hover",
    secondary: "border border-control bg-panel px-4 text-ink hover:border-ink hover:bg-quiet",
    quiet: "px-2 text-link hover:underline underline-offset-4",
    danger: "bg-bad px-5 text-bad-ink hover:bg-bad/85",
};
const look = (variant: Variant, className: string) =>
    `inline-flex min-h-control items-center justify-center gap-2 rounded-md py-1 text-center font-semibold ${looks[variant]} ${className}`;

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> { variant?: Variant; busy?: boolean }

/** `busy` ignores clicks while something is sent. Not with `disabled`: that would take the focus away. */
export function Button({ variant = "secondary", busy = false, className = "", onClick, ...button }: ButtonProps) {
    return (
        <button {...button} aria-disabled={busy || undefined} onClick={busy ? event => event.preventDefault() : onClick}
            className={`${look(variant, className)} disabled:pointer-events-none disabled:opacity-50 aria-disabled:cursor-progress aria-disabled:opacity-70`} />
    );
}

/** Leads to another page, but looks like a button. */
export function ButtonLink({ variant = "secondary", className = "", ...link }: LinkProps & { variant?: Variant; className?: string }) {
    return <Link {...link} className={look(variant, className)} />;
}

/** A link inside text, or with `alone` one that stands by itself and needs no line to be recognized. */
export function TextLink({ alone = false, ...link }: Omit<LinkProps, "className"> & { alone?: boolean }) {
    return <Link {...link} className={`font-medium wrap-anywhere text-link underline-offset-4 hover:underline ${alone ? "" : "underline decoration-link/35 hover:decoration-link"}`} />;
}
