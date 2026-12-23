import "@testing-library/jest-dom/vitest";
import { cleanup, configure } from "@testing-library/react";
import { afterEach, vi } from "vitest";
import { hub } from "./fakeHub";

// The management area listens for orders on all its pages, and jsdom has nothing to connect to.
vi.mock("@microsoft/signalr", () => import("./fakeHub"));

// scripts/check.sh compiles .NET at the same time, and everything here then takes longer than on a computer at rest.
configure({ asyncUtilTimeout: 5000 });

// Like Chrome, which returns a promise. React must not take it for the clean-up of an effect.
window.scrollTo = (() => Promise.resolve()) as unknown as typeof window.scrollTo;

// jsdom has no layout and no matchMedia. The window is narrow until a test calls `widen`.
const widths = new Set<MediaQueryList>();
window.matchMedia = query => {
    const list = Object.assign(new EventTarget(), { matches: false, media: query }) as unknown as MediaQueryList;
    widths.add(list);
    return list;
};
/** Like turning a tablet: every question about the width is now answered with yes. */
export function widen() {
    for (const list of widths) list.dispatchEvent(Object.assign(new Event("change"), { matches: true }));
}

// jsdom knows <dialog> but cannot open one. Does what Chromium does: Escape asks the dialog opened last with a "cancel"
// event and then closes it, but a second Escape in a row closes without asking. Closing gives the focus back.
const open: { dialog: HTMLDialogElement; openedBy: HTMLElement | null; asked: boolean }[] = [];
HTMLDialogElement.prototype.showModal = function () {
    if (this.open) throw new Error("The dialog is already open");
    open.push({ dialog: this, openedBy: document.activeElement as HTMLElement | null, asked: false });
    this.open = true;
    this.querySelector("button")?.focus();
};
HTMLDialogElement.prototype.close = function () {
    if (!this.open) return;
    this.open = false;
    open.splice(open.findIndex(({ dialog }) => dialog === this), 1)[0]!.openedBy?.focus();
    setTimeout(() => this.dispatchEvent(new Event("close")));
};
document.addEventListener("keydown", event => {
    const top = open.at(-1);
    if (event.key !== "Escape" || !top) return;
    const mayClose = top.asked || top.dialog.dispatchEvent(new Event("cancel", { cancelable: true }));
    top.asked = true;
    if (mayClose) top.dialog.close();
});

afterEach(() => {
    cleanup();
    localStorage.clear();
    sessionStorage.clear();
    vi.unstubAllGlobals();
    hub.reset();
    widths.clear();
});
