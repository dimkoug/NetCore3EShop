import type { ReactNode } from "react";

const looks = {
    wide: "page-width pt-3.5 pb-9 sm:pt-5",
    // One panel in the middle, for pages with little on them.
    narrow: "mx-auto my-4 w-[min(30rem,100%-1.25rem)] rounded-md bg-panel px-5 py-6 sm:my-10 sm:px-8 sm:py-8",
};

/** The content between header and footer. `white` is for a page that is one large sheet. */
export function Page({ narrow = false, white = false, children }: { narrow?: boolean; white?: boolean; children: ReactNode }) {
    return <div className={white ? "flex-1 bg-panel" : ""}><div className={narrow ? looks.narrow : looks.wide}>{children}</div></div>;
}
