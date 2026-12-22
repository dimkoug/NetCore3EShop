import { useId, type ComponentPropsWithRef, type ReactNode } from "react";

interface Notes { help?: ReactNode; error?: string }

/** What an input needs so that screen readers read its help and error, after what the caller already refers to. */
function useNotes({ help, error }: Notes, input: { id?: string; "aria-describedby"?: string }) {
    const own = useId();
    const id = input.id ?? own;
    return {
        id,
        "aria-invalid": error ? true : undefined,
        "aria-describedby": [input["aria-describedby"], help && `${id}-help`, error && `${id}-error`].filter(Boolean).join(" ") || undefined,
    };
}

function NoteTexts({ id, help, error }: Notes & { id: string }) {
    return <>
        {help && <p id={`${id}-help`} className="mt-1 text-[0.9em] text-muted">{help}</p>}
        {error && <p id={`${id}-error`} className="mt-1 font-semibold text-bad">{error}</p>}
    </>;
}

type FieldProps = Notes & { label: string; optional?: boolean; className?: string } & (
    | { as?: "input" } & ComponentPropsWithRef<"input">
    | { as: "select" } & ComponentPropsWithRef<"select">
    | { as: "textarea" } & ComponentPropsWithRef<"textarea">);

/** A labelled input, list or text area. Required unless marked as optional. `className` is for its place in the form. */
export function Field({ as = "input", label, help, error, optional = false, className = "", ...input }: FieldProps) {
    const notes = useNotes({ help, error }, input);
    // One of three elements whose props TypeScript cannot tell apart here.
    const Input = as as "input";
    return (
        <div className={className}>
            <label htmlFor={notes.id} className="font-semibold">{label}</label>
            {optional && <span className="text-muted"> (optional)</span>}
            <Input required={!optional} {...input as ComponentPropsWithRef<"input">} {...notes}
                className={`mt-1 block w-full rounded-md border bg-page px-3 py-1.5 file:mr-3 file:font-semibold file:underline file:underline-offset-4 disabled:cursor-not-allowed disabled:border-line disabled:bg-surface disabled:text-muted ${error ? "border-2 border-bad" : "border-control"} ${as === "textarea" ? "min-h-32" : "min-h-control"}`} />
            <NoteTexts id={notes.id} help={help} error={error} />
        </div>
    );
}

// Drawn here because the browser's own ones turn brownish in the dark. They come back where the system sets the colours.
const box = "mt-[0.2em] size-[1.2em] shrink-0 appearance-none border bg-page checked:border-action disabled:border-line disabled:bg-surface forced-colors:appearance-auto";
const dot = "rounded-full checked:border-[0.36em] checked:disabled:border-control";
const tick = "rounded-xs checked:bg-action checked:disabled:border-control checked:disabled:bg-control checked:before:block checked:before:size-full checked:before:bg-action-ink checked:before:[clip-path:polygon(18%_52%,29%_41%,43%_55%,72%_24%,83%_35%,43%_77%)]";

type ChoiceProps = Notes & ComponentPropsWithRef<"input"> & { type: "checkbox" | "radio" };

/** A checkbox or radio button with its text. `className` is for its place in the form. */
export function Choice({ children, help, error, className = "", ...input }: ChoiceProps) {
    const notes = useNotes({ help, error }, input);
    return (
        <div className={`py-1.5 ${className}`}>
            <label className="flex items-start gap-2.5 has-disabled:cursor-not-allowed has-disabled:text-muted">
                <input {...input} {...notes} className={`${box} ${error ? "border-bad" : "border-control"} ${input.type === "radio" ? dot : tick}`} />{children}
            </label>
            <div className="pl-[calc(1.2em+0.625rem)]"><NoteTexts id={notes.id} help={help} error={error} /></div>
        </div>
    );
}

/** Why a form was not accepted. */
export function FormError({ message }: { message: string }) {
    return message ? <p role="alert" className="border-l-4 border-bad bg-bad/10 px-4 py-3 font-semibold text-bad">{message}</p> : null;
}
