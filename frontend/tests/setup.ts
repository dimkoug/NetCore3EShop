import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterEach, vi } from "vitest";

// Like Chrome, which returns a promise. React must not take it for the clean-up of an effect.
window.scrollTo = (() => Promise.resolve()) as unknown as typeof window.scrollTo;

afterEach(() => {
    cleanup();
    localStorage.clear();
    sessionStorage.clear();
    vi.unstubAllGlobals();
});
