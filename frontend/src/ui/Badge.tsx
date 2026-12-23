import type { ReactNode } from "react";

const tones = {
    neutral: "bg-muted/15 text-ink", good: "bg-good/15 text-good", warning: "bg-warning/15 text-warning", bad: "bg-bad/12 text-bad",
};

/** A state in a word or two. The text has to say it all, because not everyone sees the colour. */
export function Badge({ tone = "neutral", children }: { tone?: keyof typeof tones; children: ReactNode }) {
    return <span className={`inline-block rounded-sm wrap-normal px-2 py-0.5 text-[0.9em] leading-snug font-semibold ${tones[tone]}`}>{children}</span>;
}
