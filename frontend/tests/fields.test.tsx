import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useState } from "react";
import { describe, expect, test } from "vitest";
import { FieldInput, type Field } from "../src/manage/fields";
import { ManageContext } from "../src/manage/manageApi";
import { request } from "../src/api";
import { fakeManageApi } from "./fakeManageApi";

const signedIn = {
    signedIn: true,
    send: <T,>(path: string, options = {}) => request<T>(`/manage${path}`, { ...options, token: async () => "token-1" }),
    askToSignIn: () => {},
    setUnsaved: () => {},
};

function show(field: Field, initial: unknown) {
    const seen = { value: initial };
    function Form() {
        const [value, setValue] = useState(initial);
        seen.value = value;
        return <FieldInput field={field} value={value} onChange={setValue} onBusy={() => {}} />;
    }
    render(<ManageContext value={signedIn}><Form /></ManageContext>);
    return { user: userEvent.setup(), seen };
}

describe("a group of checkboxes", () => {
    const field: Field = { name: "tags", label: "Tags", kind: "select", options: "tags", multiple: true };

    test("says that its choices are loading, and that they could not be loaded", async () => {
        let answer = (_: [number, unknown?]) => {};
        const api = fakeManageApi({ overrides: { "GET /tags/options": () => new Promise(resolve => { answer = resolve; }) } });
        const { user } = show(field, []);

        expect(screen.getByText("Loading…")).toBeVisible();
        await waitFor(() => expect(api.calls()).toHaveLength(1));
        await act(async () => answer([500]));
        await user.click(await screen.findByRole("button", { name: "Try again" }));
        expect(screen.getByText("Loading…")).toBeVisible();
        expect(screen.queryByRole("button", { name: "Try again" })).toBeNull();
        await waitFor(() => expect(api.calls()).toHaveLength(2));
        await act(async () => answer([200, [{ id: 1, title: "Sale" }]]));

        expect(await screen.findByRole("checkbox", { name: "Sale" })).toBeVisible();
        expect(screen.queryByText("Loading…")).toBeNull();
    });
});

describe("choosing products from a long list", () => {
    const field: Field = { name: "ids", label: "Products", kind: "picker", source: "products", multiple: true };

    test("shows the titles of those already chosen, and lets go of one", async () => {
        const api = fakeManageApi();
        const { user, seen } = show(field, [3, 7]);

        await user.click(await screen.findByRole("button", { name: "Remove Product 3" }));

        expect(seen.value).toEqual([7]);
        expect(api.calls()).toContain("GET /api/manage/products/options?ids=3&ids=7");
    });

    test("finds more by their title, without those already chosen", async () => {
        fakeManageApi();
        const { user, seen } = show(field, [25]);

        await user.type(screen.getByRole("searchbox", { name: "Products" }), "product 2");
        await user.click(await screen.findByRole("button", { name: "Product 21" }));

        expect(seen.value).toEqual([25, 21]);
        expect(await screen.findByRole("button", { name: "Remove Product 21" })).toBeVisible();
        expect(screen.queryByRole("button", { name: "Product 25" })).toBeNull();
    });

    test("says when nothing matches", async () => {
        fakeManageApi();
        const { user } = show(field, []);

        await user.type(screen.getByRole("searchbox", { name: "Products" }), "xyz");

        expect(await screen.findByText("Nothing found.")).toBeVisible();
    });

    test("a single one replaces the last, and can be none", async () => {
        fakeManageApi();
        const { user, seen } = show({ name: "parentId", label: "Parent", kind: "picker", source: "products" }, 1);

        await user.type(screen.getByRole("searchbox", { name: "Parent" }), "product 2");
        await user.click(await screen.findByRole("button", { name: "Product 2" }));
        expect(seen.value).toBe(2);
        await user.click(await screen.findByRole("button", { name: "Remove Product 2" }));
        await waitFor(() => expect(seen.value).toBeNull());
    });
});
