import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterEach, vi } from "vitest";

// Like Chrome, which returns a promise. React must not take it for the clean-up of an effect.
window.scrollTo = (() => Promise.resolve()) as unknown as typeof window.scrollTo;

// jsdom knows <dialog> but cannot open one. Does what browsers do: Escape closes the dialog, closing gives the focus back.
const openedBy = new WeakMap<HTMLDialogElement, Element | null>();
HTMLDialogElement.prototype.showModal = function () {
    openedBy.set(this, document.activeElement);
    this.open = true;
    this.querySelector("button")?.focus();
};
HTMLDialogElement.prototype.close = function () {
    if (!this.open) return;
    this.open = false;
    (openedBy.get(this) as HTMLElement | null)?.focus();
    setTimeout(() => this.dispatchEvent(new Event("close")));
};
document.addEventListener("keydown", event => {
    if (event.key === "Escape") document.querySelector<HTMLDialogElement>("dialog[open]")?.close();
});

afterEach(() => {
    cleanup();
    localStorage.clear();
    sessionStorage.clear();
    vi.unstubAllGlobals();
});
