import type { ButtonHTMLAttributes } from "react";
import { Link, type LinkProps } from "react-router";

export type Variant = "primary" | "secondary" | "quiet" | "danger";

const looks: Record<Variant, string> = {
    primary: "bg-action px-5 text-action-ink hover:bg-action-hover",
    secondary: "border border-control bg-page px-4 text-ink hover:border-ink hover:bg-surface",
    quiet: "px-2 text-ink underline decoration-control underline-offset-4 hover:bg-surface hover:decoration-ink",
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

/** A link inside text. */
export function TextLink(link: Omit<LinkProps, "className">) {
    return <Link {...link} className="font-semibold underline decoration-control underline-offset-4 hover:decoration-ink" />;
}
