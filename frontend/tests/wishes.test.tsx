import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router";
import { describe, expect, test } from "vitest";
import { App } from "../src/App";
import { fakeApi } from "./fakeApi";

const card = (id: number, title: string) => ({ id, title, brand: "Aurora", price: 10, offerPrice: null, picture: "/a.svg", soldOut: false });
const details = (id: number, title: string, more: object = {}) => ({
    ...card(id, title), description: null, pictures: ["/a.svg"], features: [], related: [], boughtTogether: [], categoryId: 2, deliveryOptions: [], left: null, rating: null, ...more,
});

function open(address: string, signedIn = true) {
    if (signedIn) sessionStorage.setItem("session", JSON.stringify({ email: "ada@example.com", accessToken: "token-1", refreshToken: "refresh-1", expiresAt: Date.now() + 3_600_000, roles: [] }));
    const view = render(<MemoryRouter initialEntries={[address]}><App /></MemoryRouter>);
    return { user: userEvent.setup(), leave: view.unmount };
}
/** An account whose wish list remembers. */
function withWishes(...start: number[]) {
    let wishes = start;
    const answers = Object.fromEntries([1, 11].flatMap(id => [
        [`PUT /account/wishes/${id}`, () => { wishes = [id, ...wishes]; return [204] as [number]; }],
        [`DELETE /account/wishes/${id}`, () => { wishes = wishes.filter(w => w !== id); return [204] as [number]; }],
    ]));
    return { ...answers, "GET /account/wishes": () => [200, wishes.map(id => card(id, id === 1 ? "Aurora One" : "Pelagos Logo Tee"))] as [number, unknown] };
}

describe("the wish list", () => {
    test("gets a product from its page and loses it again", async () => {
        const api = fakeApi(withWishes());
        const { user } = open("/product/1");

        await user.click(await screen.findByRole("button", { name: "Add to wish list" }));
        await user.click(await screen.findByRole("button", { name: "Remove from wish list" }));
        expect(await screen.findByRole("button", { name: "Add to wish list" })).toBeVisible();
        expect(api.calls()).toEqual(expect.arrayContaining(["PUT /api/account/wishes/1", "DELETE /api/account/wishes/1"]));
    });

    test("asks a guest to sign in", async () => {
        fakeApi();
        const { user } = open("/product/1", false);

        await user.click(await screen.findByRole("link", { name: "Add to wish list" }));
        expect(await screen.findByRole("heading", { level: 1, name: "Sign in" })).toBeVisible();
    });

    test("is found from the account, sells, and lets go of a product", async () => {
        fakeApi(withWishes(11, 1));
        const { user } = open("/account");

        await user.click(within(await screen.findByRole("main")).getByRole("link", { name: "Wish list" }));
        expect(await screen.findByRole("heading", { level: 1, name: "Wish list" })).toBeVisible();
        await user.click(await screen.findByRole("button", { name: "Add Aurora One to cart" }));
        expect(await screen.findByText(/Aurora One is in your cart/)).toBeVisible();

        await user.click(screen.getByRole("button", { name: "Remove Pelagos Logo Tee" }));
        await waitFor(() => expect(screen.queryByText("Pelagos Logo Tee")).toBeNull());
        await user.click(screen.getByRole("button", { name: "Remove Aurora One" }));
        expect(await screen.findByText("Your wish list is empty.")).toBeVisible();
    });

    test("is only for customers who are signed in", async () => {
        fakeApi();
        open("/account/wishes", false);
        expect(await screen.findByRole("heading", { level: 1, name: "Sign in" })).toBeVisible();
    });
});

describe("saving for later", () => {
    test("moves a product from the cart to the wish list", async () => {
        const api = fakeApi(withWishes());
        const { user } = open("/product/1");
        await user.click(await screen.findByRole("button", { name: "Add to cart" }));
        await user.click(await screen.findByRole("link", { name: "Cart, 1 item" }));

        await user.click(await screen.findByRole("button", { name: "Save Aurora One for later" }));

        expect(await screen.findByText("Your cart is empty.")).toBeVisible();
        expect(screen.getByText("Aurora One is in your wish list.")).toBeVisible();
        const calls = api.calls();
        expect(calls.indexOf("PUT /api/account/wishes/1")).toBeLessThan(calls.indexOf("DELETE /api/carts/cart-1/items/1"));
    });

    test("leaves it in the cart when that fails", async () => {
        fakeApi({ "PUT /account/wishes/1": () => [400, { status: 400, detail: "Your wish list is full. Remove something first." }] });
        const { user } = open("/product/1");
        await user.click(await screen.findByRole("button", { name: "Add to cart" }));
        await user.click(await screen.findByRole("link", { name: "Cart, 1 item" }));
        await user.click(await screen.findByRole("button", { name: "Save Aurora One for later" }));

        expect(await screen.findByRole("alert")).toHaveTextContent("Your wish list is full.");
        expect(screen.getByRole("button", { name: "Remove Aurora One" })).toBeVisible();
    });

    test("is not offered to guests", async () => {
        fakeApi();
        const { user } = open("/product/1", false);
        await user.click(await screen.findByRole("button", { name: "Add to cart" }));
        await user.click(await screen.findByRole("link", { name: "Cart, 1 item" }));

        expect(await screen.findByRole("button", { name: "Remove Aurora One" })).toBeVisible();
        expect(screen.queryByRole("button", { name: /for later/ })).toBeNull();
    });
});

describe("the page of a product", () => {
    const pages = { "GET /products/1": () => [200, details(1, "Aurora One")] as [number, unknown], "GET /products/2": () => [200, details(2, "Second")] as [number, unknown] };

    test("shows what is often bought with it", async () => {
        fakeApi({ "GET /products/1": () => [200, details(1, "Aurora One", { boughtTogether: [card(5, "Charger")] })] });
        open("/product/1", false);

        expect(within(await screen.findByRole("region", { name: "Often bought together" })).getByRole("link", { name: "Charger" })).toBeVisible();
    });

    test("shows what was looked at before, only from this browser", async () => {
        const api = fakeApi({ ...pages, "GET /products/by-id": () => [200, [card(1, "Aurora One")]] });
        const first = open("/product/1", false);
        await screen.findByRole("heading", { level: 1, name: "Aurora One" });
        expect(screen.queryByRole("region", { name: "Recently viewed" })).toBeNull();
        first.leave();

        open("/product/2", false);
        expect(within(await screen.findByRole("region", { name: "Recently viewed" })).getByRole("link", { name: "Aurora One" })).toBeVisible();
        expect(api.calls()).toContain("GET /api/products/by-id?ids=1");
    });

    test("survives a broken memory, and signing out forgets", async () => {
        localStorage.setItem("recent", "{not json");
        fakeApi(pages);
        const { user } = open("/product/1");
        await screen.findByRole("heading", { level: 1, name: "Aurora One" });
        await waitFor(() => expect(localStorage.getItem("recent")).toBe("[1]"));

        await user.click(screen.getByRole("link", { name: "Account" }));
        await user.click(within(await screen.findByRole("main")).getByRole("button", { name: "Sign out" }));
        expect(localStorage.getItem("recent")).toBeNull();
    });
});
