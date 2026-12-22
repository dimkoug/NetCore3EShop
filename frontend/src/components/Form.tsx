import type { InputHTMLAttributes } from "react";

interface FieldProps extends InputHTMLAttributes<HTMLInputElement> { label: string; name: string; optional?: boolean }

/** A labelled input. Fields are required unless marked as optional. */
export function Field({ label, optional, className = "", ...input }: FieldProps) {
    return (
        <div className={className}>
            <label htmlFor={input.name} className="font-medium">{label}</label>
            {optional && <span className="text-muted"> (optional)</span>}
            <input id={input.name} required={!optional} className="field" {...input} />
        </div>
    );
}

export function FormError({ message }: { message: string }) {
    return message ? <p role="alert" className="rounded-md border border-danger px-4 py-3 text-danger">{message}</p> : null;
}
