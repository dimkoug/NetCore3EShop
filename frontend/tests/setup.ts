import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterEach, vi } from "vitest";
import { hub } from "./fakeHub";

// The management area listens for orders on all its pages, and jsdom has nothing to connect to.
vi.mock("@microsoft/signalr", () => import("./fakeHub"));

// Like Chrome, which returns a promise. React must not take it for the clean-up of an effect.
window.scrollTo = (() => Promise.resolve()) as unknown as typeof window.scrollTo;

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
});
