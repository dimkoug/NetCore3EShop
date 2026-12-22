import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router";
import { describe, expect, test } from "vitest";
import { App } from "../src/App";
import { fakeApi } from "./fakeApi";

function open(address: string) {
    render(<MemoryRouter initialEntries={[address]}><App /></MemoryRouter>);
    return userEvent.setup();
}

async function signIn(user: ReturnType<typeof userEvent.setup>, password = "Passw0rd!") {
    await user.type(await screen.findByLabelText("Email"), "ada@example.com");
    await user.type(screen.getByLabelText("Password"), password);
    await user.click(screen.getByRole("button", { name: "Sign in" }));
}

const addTee = { name: "Add Pelagos Logo Tee to cart" };

describe("browsing", () => {
    test("the home page shows products with their prices", async () => {
        fakeApi();
        open("/");

        const product = (await screen.findByRole("link", { name: "Aurora One" })).closest("article")!;
        expect(within(product).getByText("€699.00")).toBeVisible();
        expect(within(product).getByText("Aurora")).toBeVisible();
    });

    test("searching shows only what matches", async () => {
        const api = fakeApi();
        const user = open("/");

        await user.type(await screen.findByRole("searchbox", { name: "Search products" }), "tee{Enter}");

        expect(await screen.findByRole("heading", { name: "Results for “tee”" })).toBeVisible();
        await waitFor(() => expect(screen.queryByRole("link", { name: "Aurora One" })).toBeNull());
        expect(api.calls()).toContain("GET /api/products?q=tee");
    });

    test("a search without results says so", async () => {
        fakeApi();
        open("/?q=nothing");

        expect(await screen.findByText(/No products found/)).toBeVisible();
    });

    test("filters are combined and start again at the first page", async () => {
        const api = fakeApi();
        const user = open("/?page=2");

        await user.click(await screen.findByRole("checkbox", { name: "Black" }));
        await user.click(screen.getByRole("checkbox", { name: "Red" }));

        await waitFor(() => expect(api.calls()).toContain("GET /api/products?attribute=Black&attribute=Red"));
        expect(screen.getByRole("checkbox", { name: "Black" })).toBeChecked();
    });

    test("the next page is one click away", async () => {
        const api = fakeApi();
        const user = open("/");

        await user.click(await screen.findByRole("link", { name: "Next" }));

        expect(await screen.findByText("Page 2 of 3")).toBeVisible();
        expect(api.calls()).toContain("GET /api/products?page=2");
    });

    test("a category shows its own products and filters", async () => {
        const api = fakeApi();
        const user = open("/");

        await user.click(await screen.findByRole("button", { name: "Categories" }));
        await user.click(await screen.findByRole("link", { name: "Shoes" }));

        expect(await screen.findByRole("heading", { level: 1, name: "Shoes" })).toBeVisible();
        expect(api.calls()).toEqual(expect.arrayContaining(["GET /api/products?categoryId=2", "GET /api/filters?categoryId=2"]));
        expect(screen.queryByRole("link", { name: "Clothing" })).toBeNull();
    });

    test("a product page shows its details and related products", async () => {
        fakeApi();
        open("/product/1");

        expect(await screen.findByRole("heading", { level: 1, name: "Aurora One" })).toBeVisible();
        expect(screen.getByText("A phone.")).toBeVisible();
        expect(screen.getByText("Black")).toBeVisible();
        expect(screen.getByRole("link", { name: "Pelagos Logo Tee" })).toHaveAttribute("href", "/product/11");
    });

    test.each(["/no-such-page", "/product/999", "/product/abc"])("%s is not found", async address => {
        fakeApi();
        open(address);

        expect(await screen.findByRole("heading", { name: "Page not found" })).toBeVisible();
    });

    test("when the server fails, trying again can fix it", async () => {
        let failing = true;
        const good = { items: [], totalCount: 0, page: 1, totalPages: 0 };
        fakeApi({ "GET /products": () => failing ? [500] : [200, good] });
        const user = open("/");

        const retry = await screen.findByRole("button", { name: "Try again" });
        failing = false;
        await user.click(retry);

        expect(await screen.findByText(/No products found/)).toBeVisible();
    });
});

describe("cart", () => {
    test("adding a product counts up and tells the visitor", async () => {
        fakeApi();
        const user = open("/");

        await user.click(await screen.findByRole("button", addTee));
        await user.click(screen.getByRole("button", addTee));

        expect(await screen.findByRole("link", { name: "Cart, 2 items" })).toBeVisible();
        expect(screen.getByRole("status")).toHaveTextContent("Pelagos Logo Tee is in your cart.");
    });

    test("two quick clicks on a fresh visit share one cart", async () => {
        const api = fakeApi();
        const user = open("/");

        await user.dblClick(await screen.findByRole("button", addTee));

        await screen.findByRole("link", { name: "Cart, 2 items" });
        expect(api.calls().filter(c => c === "POST /api/carts")).toHaveLength(1);
    });

    test("quantities can be changed until the cart is empty", async () => {
        fakeApi();
        const user = open("/");
        await user.click(await screen.findByRole("button", addTee));
        await user.click(await screen.findByRole("link", { name: "Cart, 1 item" }));

        await user.click(await screen.findByRole("button", { name: "One more Pelagos Logo Tee" }));
        expect(await screen.findByText("Total €39.98")).toBeVisible();

        await user.click(screen.getByRole("button", { name: "One less Pelagos Logo Tee" }));
        await user.click(screen.getByRole("button", { name: "One less Pelagos Logo Tee" }));
        expect(await screen.findByText("Your cart is empty.")).toBeVisible();
    });

    test("the cart is still there after closing the browser", async () => {
        fakeApi({ "GET /carts/cart-1": () => [200, { id: "cart-1", total: 699, lines: [{ productId: 1, title: "Aurora One", price: 699, quantity: 1, subtotal: 699 }] }] });
        localStorage.setItem("cart", "cart-1");
        open("/cart");

        expect(await screen.findByText("Total €699.00")).toBeVisible();
    });

    test("the reason is shown when a product cannot be added", async () => {
        fakeApi({ "POST /carts/cart-1/items": () => [400, { detail: "This product no longer exists." }] });
        const user = open("/");

        await user.click(await screen.findByRole("button", addTee));

        expect(await screen.findByRole("alert")).toHaveTextContent("This product no longer exists.");
    });
});

describe("account and checkout", () => {
    async function goToCheckout(user: ReturnType<typeof userEvent.setup>) {
        await user.click(await screen.findByRole("button", addTee));
        await user.click(await screen.findByRole("link", { name: "Cart, 1 item" }));
        await user.click(await screen.findByRole("link", { name: "Check out" }));
    }

    async function fillIn(user: ReturnType<typeof userEvent.setup>) {
        for (const [label, value] of Object.entries({
            "First name": "Ada", "Last name": "Lovelace", Address: "1 Main St", "Zip code": "12345", City: "Athens", Country: "Greece",
        })) await user.type(await screen.findByLabelText(label), value);
        await user.click(screen.getByRole("button", { name: "Place order" }));
    }

    test("a customer signs in on the way to the checkout and orders", async () => {
        const api = fakeApi();
        const user = open("/");

        await goToCheckout(user);
        await signIn(user);
        expect(await screen.findByLabelText("Email")).toHaveValue("ada@example.com");
        await fillIn(user);

        expect(await screen.findByText(/Your order number is 42/)).toBeVisible();
        expect(screen.getByRole("link", { name: "Cart, 0 items" })).toBeVisible();
        const order = api.requests.find(r => r.call === "POST /api/orders")!;
        expect(order.token).toBe("Bearer token-1");
        expect(order.body).toMatchObject({ cartId: "cart-1", firstName: "Ada", addressLine1: "1 Main St", country: "Greece" });
    });

    test("an order the server refuses says why and keeps what was typed", async () => {
        fakeApi({ "POST /orders": () => [400, { detail: "Your cart is empty." }] });
        const user = open("/");

        await goToCheckout(user);
        await signIn(user);
        await fillIn(user);

        expect(await screen.findByRole("alert")).toHaveTextContent("Your cart is empty.");
        expect(screen.getByLabelText("City")).toHaveValue("Athens");
    });

    test("an expired sign-in asks to sign in again", async () => {
        fakeApi({ "POST /orders": () => [401] });
        const user = open("/");

        await goToCheckout(user);
        await signIn(user);
        await fillIn(user);

        expect(await screen.findByText("Please sign in again to continue.")).toBeVisible();
    });

    test("a wrong password is refused", async () => {
        fakeApi();
        const user = open("/sign-in");

        await signIn(user, "wrong");

        expect(await screen.findByRole("alert")).toHaveTextContent("Email or password is wrong.");
    });

    test("registering signs in", async () => {
        fakeApi();
        const user = open("/register");

        await user.type(await screen.findByLabelText("Email"), "ada@example.com");
        await user.type(screen.getByLabelText("Password"), "Passw0rd!");
        await user.click(screen.getByRole("button", { name: "Create account" }));

        await user.click(await screen.findByRole("button", { name: "Sign out" }));
        expect(await screen.findByRole("link", { name: "Sign in" })).toBeVisible();
    });

    test("registering explains what the server does not accept", async () => {
        fakeApi({ "POST /auth/register": () => [400, { errors: { "": ["Username 'ada@example.com' is already taken."] } }] });
        const user = open("/register");

        await user.type(await screen.findByLabelText("Email"), "ada@example.com");
        await user.type(screen.getByLabelText("Password"), "Passw0rd!");
        await user.click(screen.getByRole("button", { name: "Create account" }));

        expect(await screen.findByRole("alert")).toHaveTextContent("already taken");
    });

    test("the password is rated while it is typed", async () => {
        fakeApi();
        const user = open("/register");

        await user.type(await screen.findByLabelText("Password"), "password");
        expect(await screen.findByText(/^Very weak/)).toBeVisible();
        expect(screen.getByText("An upper-case letter")).toHaveAttribute("data-met", "false");

        await user.clear(screen.getByLabelText("Password"));
        await user.type(screen.getByLabelText("Password"), "Correct-Horse-7-Battery");
        expect(await screen.findByText(/^Strong/)).toBeVisible();
        expect(screen.getByText("An upper-case letter")).toHaveAttribute("data-met", "true");
    });
});
