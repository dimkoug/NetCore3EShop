import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router";
import { describe, expect, test } from "vitest";
import { App } from "../src/App";
import { fakeApi } from "./fakeApi";

const address = (id: number, firstName: string, addressLine1: string) => ({
    id, firstName, lastName: "Lovelace", addressLine1, addressLine2: null, zipCode: "10558", city: "Athens", state: null, country: "Greece", email: "ada@example.com", phoneNumber: null,
});
const saved = [address(5, "Ada", "1 Main St"), address(4, "Bob <b>", "2 Side St")];

/** Signed in, with a product in the cart, at the address. */
async function openCheckout(overrides: Parameters<typeof fakeApi>[0] = { "GET /account/addresses": () => [200, saved] }) {
    sessionStorage.setItem("session", JSON.stringify({ email: "ada@example.com", accessToken: "token-1", refreshToken: "refresh-1", expiresAt: Date.now() + 3_600_000, roles: [] }));
    const api = fakeApi(overrides);
    render(<MemoryRouter initialEntries={["/products"]}><App /></MemoryRouter>);
    const user = userEvent.setup();
    await user.click(await screen.findByRole("button", { name: "Add Aurora One to cart" }));
    await user.click(await screen.findByRole("link", { name: "Cart, 1 item" }));
    await user.click(await screen.findByRole("link", { name: "Check out" }));
    await screen.findByLabelText("First name");
    return { api, user };
}
const street = () => screen.getByLabelText("Address");

describe("checkout", () => {
    test("starts with the last address, and others can be chosen", async () => {
        const { user } = await openCheckout();
        expect(street()).toHaveValue("1 Main St");

        await user.selectOptions(screen.getByLabelText("Saved addresses"), screen.getByRole("option", { name: "Bob <b> Lovelace, 2 Side St, Athens" }));
        expect(street()).toHaveValue("2 Side St");
        expect(screen.getByLabelText("First name")).toHaveValue("Bob <b>");

        await user.selectOptions(screen.getByLabelText("Saved addresses"), "Another address");
        expect(street()).toHaveValue("");
        expect(screen.getByLabelText("Email")).toHaveValue("ada@example.com");
    });

    test.each([true, false])("keeps an address only if the customer wants that: %s", async keep => {
        const { api, user } = await openCheckout();

        const choice = screen.getByRole("checkbox", { name: "Save this address for next time" });
        expect(choice).not.toBeChecked();
        if (keep) await user.click(choice);
        await user.click(screen.getByRole("button", { name: "Continue" }));
        await user.click(await screen.findByRole("button", { name: "Continue" }));
        await user.click(await screen.findByRole("button", { name: "Place order" }));

        await screen.findByRole("heading", { name: "Thank you!" });
        expect(api.requests.find(r => r.call === "POST /api/orders")!.body).toMatchObject({ addressLine1: "1 Main St", saveAddress: keep });
    });

    test("what was typed is still there after going back", async () => {
        const { user } = await openCheckout();
        await user.clear(street());
        await user.type(street(), "3 New St");
        await user.click(screen.getByRole("button", { name: "Continue" }));

        await user.click(await screen.findByRole("link", { name: "Back" }));

        expect(await screen.findByLabelText("Address")).toHaveValue("3 New St");
    });

    test("works without saved addresses, and when they cannot be loaded", async () => {
        await openCheckout({ "GET /account/addresses": () => [500] });

        expect(street()).toHaveValue("");
        expect(screen.queryByLabelText("Saved addresses")).toBeNull();
    });
});

test("a guest is not offered to save anything", async () => {
    const api = fakeApi();
    render(<MemoryRouter initialEntries={["/products"]}><App /></MemoryRouter>);
    const user = userEvent.setup();
    await user.click(await screen.findByRole("button", { name: "Add Aurora One to cart" }));
    await user.click(await screen.findByRole("link", { name: "Cart, 1 item" }));
    await user.click(await screen.findByRole("link", { name: "Check out" }));
    await user.click(await screen.findByRole("button", { name: "Continue as guest" }));

    await screen.findByLabelText("First name");
    expect(screen.queryByRole("checkbox")).toBeNull();
    expect(api.calls()).not.toContain("GET /api/account/addresses");
});

test("the account page shows the addresses and deletes one", async () => {
    let left = saved;
    sessionStorage.setItem("session", JSON.stringify({ email: "ada@example.com", accessToken: "token-1", refreshToken: "refresh-1", expiresAt: Date.now() + 3_600_000, roles: [] }));
    fakeApi({ "GET /account/addresses": () => [200, left], "DELETE /account/addresses/4": () => { left = left.slice(0, 1); return [204]; } });
    render(<MemoryRouter initialEntries={["/account"]}><App /></MemoryRouter>);
    const user = userEvent.setup();

    const panel = within(await screen.findByRole("region", { name: "Saved addresses" }));
    await user.click(panel.getByRole("button", { name: "Delete 2 Side St" }));

    await waitFor(() => expect(panel.queryByText(/2 Side St/)).toBeNull());
    expect(panel.getByText(/1 Main St/)).toBeVisible();
});
