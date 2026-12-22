import { useId, type ComponentPropsWithRef, type ReactNode } from "react";

interface Texts { label: string; help?: ReactNode; error?: string; optional?: boolean; className?: string }
type FieldProps = Texts & (
    | { as?: "input" } & ComponentPropsWithRef<"input">
    | { as: "select" } & ComponentPropsWithRef<"select">
    | { as: "textarea" } & ComponentPropsWithRef<"textarea">);

/** A labelled input, list or text area. Required unless marked as optional. `className` is for its place in the form. */
export function Field({ as = "input", label, help, error, optional = false, className = "", ...input }: FieldProps) {
    const own = useId();
    const id = input.id ?? own;
    const describedBy = [help && `${id}-help`, error && `${id}-error`].filter(Boolean).join(" ") || undefined;
    // One of three elements whose props TypeScript cannot tell apart here.
    const Input = as as "input";
    return (
        <div className={className}>
            <label htmlFor={id} className="font-semibold">{label}</label>
            {optional && <span className="text-muted"> (optional)</span>}
            <Input required={!optional} {...input as ComponentPropsWithRef<"input">} id={id}
                aria-invalid={error ? true : undefined} aria-describedby={describedBy}
                className={`mt-1 block min-h-control w-full rounded-md border bg-page px-3 py-1.5 file:mr-3 file:font-semibold file:underline file:underline-offset-4 ${error ? "border-2 border-bad" : "border-control"} ${as === "textarea" ? "min-h-32" : ""}`} />
            {help && <p id={`${id}-help`} className="mt-1 text-[0.9em] text-muted">{help}</p>}
            {error && <p id={`${id}-error`} className="mt-1 font-semibold text-bad">{error}</p>}
        </div>
    );
}

// Drawn here because the browser's own ones turn brownish in the dark. They come back where the system sets the colours.
const box = "mt-[0.2em] size-[1.2em] shrink-0 appearance-none border border-control bg-page checked:border-action forced-colors:appearance-auto";
const dot = "rounded-full checked:border-[0.36em]";
const tick = "rounded-xs checked:bg-action checked:before:block checked:before:size-full checked:before:bg-action-ink checked:before:[clip-path:polygon(18%_52%,29%_41%,43%_55%,72%_24%,83%_35%,43%_77%)]";

/** A checkbox or radio button with its text. */
export function Choice({ children, ...input }: ComponentPropsWithRef<"input"> & { type: "checkbox" | "radio" }) {
    return (
        <label className="flex items-start gap-2.5 py-1.5">
            <input {...input} className={`${box} ${input.type === "radio" ? dot : tick}`} />{children}
        </label>
    );
}

/** Why a form was not accepted. */
export function FormError({ message }: { message: string }) {
    return message ? <p role="alert" className="border-l-4 border-bad bg-bad/10 px-4 py-3 font-semibold text-bad">{message}</p> : null;
}
