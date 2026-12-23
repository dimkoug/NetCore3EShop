import { cleanup, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router";
import { afterEach, describe, expect, test, vi } from "vitest";
import { App } from "../src/App";
import { emptyCart } from "../src/api";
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

        await user.type(await screen.findByRole("combobox", { name: "Search products" }), "tee{Enter}");

        expect(await screen.findByRole("heading", { name: "Results for “tee”" })).toBeVisible();
        await waitFor(() => expect(screen.queryByRole("link", { name: "Aurora One" })).toBeNull());
        expect(api.calls()).toContain("GET /api/products?q=tee");
    });

    test("a search without results says so", async () => {
        fakeApi();
        open("/products?q=nothing");

        expect(await screen.findByText(/No products found/)).toBeVisible();
    });

    test("filters are combined and start again at the first page", async () => {
        const api = fakeApi();
        const user = open("/products?page=2");

        await user.click(await screen.findByRole("checkbox", { name: "Black" }));
        await user.click(screen.getByRole("checkbox", { name: "Red" }));

        await waitFor(() => expect(api.calls()).toContain("GET /api/products?attribute=Black&attribute=Red"));
        expect(screen.getByRole("checkbox", { name: "Black" })).toBeChecked();
    });

    test("a page past the end leads back and does not claim that nothing was found", async () => {
        fakeApi({ "GET /products": () => [200, { items: [], totalCount: 30, page: 5, totalPages: 3 }] });
        open("/products?page=5");

        expect(await screen.findByRole("link", { name: "Last page" })).toHaveAttribute("href", "/products?page=3");
        expect(screen.queryByText(/No products found/)).toBeNull();
    });

    test("the next page is one click away", async () => {
        const api = fakeApi();
        const user = open("/products");

        await user.click(await screen.findByRole("link", { name: "Next" }));

        expect(await screen.findByText("Page 2 of 3")).toBeVisible();
        expect(api.calls()).toContain("GET /api/products?page=2");
    });

    test("a category shows its own products and filters", async () => {
        const api = fakeApi();
        const user = open("/");

        await user.click(await screen.findByRole("button", { name: "All categories" }));
        const menu = within(await screen.findByRole("navigation", { name: "Categories" }));
        expect(menu.queryByRole("link", { name: "Clothing" })).toBeNull();
        await user.click(await menu.findByRole("link", { name: "Shoes" }));

        expect(await screen.findByRole("heading", { level: 1, name: "Shoes" })).toBeVisible();
        expect(api.calls()).toEqual(expect.arrayContaining(["GET /api/products?categoryId=2", "GET /api/filters?categoryId=2"]));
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
        const user = open("/products");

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
        fakeApi({ "GET /carts/cart-1": () => [200, { ...emptyCart, id: "cart-1", total: 699, lines: [{ productId: 1, title: "Aurora One", price: 699, quantity: 1, subtotal: 699 }] }] });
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

describe("offers", () => {
    async function openCart(user: ReturnType<typeof userEvent.setup>) {
        await user.click(await screen.findByRole("button", { name: "Add Aurora One to cart" }));
        await user.click(await screen.findByRole("link", { name: "Cart, 1 item" }));
        await screen.findByRole("heading", { name: "Your cart" });
    }

    test("a cheaper price is shown with the normal one", async () => {
        const product = { id: 1, title: "Aurora One", brand: "Aurora", price: 699, offerPrice: 599, picture: "/p.svg" };
        fakeApi({
            "GET /products": () => [200, { items: [product], totalCount: 1, page: 1, totalPages: 1 }],
            "GET /products/1": () => [200, {
                ...product, description: null, pictures: ["/p.svg"], features: [], related: [], categoryId: null, deliveryOptions: [],
            }],
        });
        const user = open("/products");

        const article = (await screen.findByRole("link", { name: "Aurora One" })).closest("article")!;
        expect(article).toHaveTextContent("€599.00 instead of €699.00");

        await user.click(within(article).getByRole("link", { name: "Aurora One" }));
        await screen.findByRole("heading", { level: 1, name: "Aurora One" });
        const facts = screen.getByRole("heading", { level: 1, name: "Aurora One" }).parentElement!;
        expect(facts).toHaveTextContent("€599.00 instead of €699.00");
    });

    test("a coupon code lowers the total until it is removed", async () => {
        fakeApi();
        const user = open("/");
        await openCart(user);

        await user.type(await screen.findByLabelText("Coupon code or voucher"), "save10{Enter}");
        expect(await screen.findByText("Total €629.10")).toBeVisible();
        expect(screen.getByText("Welcome").parentElement).toHaveTextContent("−€69.90");
        expect(screen.getByLabelText("Coupon code or voucher")).toHaveValue("");

        await user.click(screen.getByRole("button", { name: "Remove code SAVE10" }));
        expect(await screen.findByText("Total €699.00")).toBeVisible();
    });

    test("a wrong code and a code that does not count are explained", async () => {
        fakeApi();
        const user = open("/");
        await openCart(user);

        await user.type(await screen.findByLabelText("Coupon code or voucher"), "nope{Enter}");
        expect(await screen.findByRole("alert")).toHaveTextContent("This code is not valid.");
        expect(screen.getByLabelText("Coupon code or voucher")).toHaveValue("nope");

        await user.clear(screen.getByLabelText("Coupon code or voucher"));
        await user.type(screen.getByLabelText("Coupon code or voucher"), "later{Enter}");
        expect(await screen.findByText(/does not count for this cart now/)).toBeVisible();
    });

    test("delivery and payment can be chosen, and a gift is announced", async () => {
        const api = fakeApi();
        const user = open("/");
        await openCart(user);
        expect(screen.getByText("Pelagos Logo Tee").parentElement).toHaveTextContent("Free");

        await user.click(await screen.findByRole("radio", { name: "Next day, €5.00" }));
        expect(await screen.findByText("Total €704.00")).toBeVisible();
        await user.click(screen.getByRole("radio", { name: "Cash on delivery" }));

        await waitFor(() => expect(api.requests.at(-1)!.body).toEqual({ delivery: "Express", payment: "CashOnDelivery", useCredit: false }));
    });

    test("points and credit are for signed-in customers", async () => {
        const api = fakeApi();
        const user = open("/");
        await openCart(user);
        expect(screen.queryByText(/120 points/)).toBeNull();

        await user.click(within(screen.getByRole("main")).getByRole("link", { name: "Sign in" }));
        await signIn(user);

        await user.click(await screen.findByRole("button", { name: "Use points for Points for euros" }));
        expect(await screen.findByText("Total €694.00")).toBeVisible();
        await user.click(screen.getByRole("checkbox", { name: "Use my credit of €8.00" }));
        expect(await screen.findByText("To pay €686.00")).toBeVisible();
        expect(api.requests.at(-1)!.token).toBe("Bearer token-1");

        await user.click(screen.getByRole("button", { name: "Do not use points for Points for euros" }));
        expect(await screen.findByText("Total €699.00")).toBeVisible();
    });

    test("customers see their benefits and can enter their birthday", async () => {
        fakeApi();
        const user = open("/account");
        await signIn(user);

        expect(await screen.findByText("FRIEND22")).toBeVisible();
        expect(screen.getByText("120")).toBeVisible();
        expect(screen.getByText("Gold")).toBeVisible();
        expect(screen.getByRole("link", { name: "your personal link" })).toHaveAttribute("href", "/register?referralCode=FRIEND22");

        await user.type(screen.getByLabelText("Birthday"), "1990-05-17");
        await user.click(screen.getByRole("button", { name: "Save birthday" }));
        expect(await screen.findByText("17 May 1990")).toBeVisible();
        expect(screen.queryByLabelText("Birthday")).toBeNull();
    });

    test("the referral code of a personal link is sent when registering", async () => {
        const api = fakeApi();
        const user = open("/register?referralCode=FRIEND22");

        await user.type(await screen.findByLabelText("Email"), "ada@example.com");
        await user.type(screen.getByLabelText("Password"), "Passw0rd!");
        expect(screen.getByLabelText("Referral code of a friend")).toHaveValue("FRIEND22");
        await user.click(screen.getByRole("button", { name: "Create account" }));

        await screen.findByRole("button", { name: "Sign out" });
        expect(api.requests.find(r => r.call === "POST /api/auth/register")!.body)
            .toEqual({ email: "ada@example.com", password: "Passw0rd!", referralCode: "FRIEND22", birthday: null, wantsNews: false });
    });

    test("emails about offers are off until the customer wants them", async () => {
        const api = fakeApi();
        const user = open("/account");
        await signIn(user);

        const news = await screen.findByRole("checkbox", { name: /emails about offers/ });
        expect(news).not.toBeChecked();
        await user.click(news);
        await waitFor(() => expect(news).toBeChecked());
        expect(api.requests.at(-1)).toMatchObject({ call: "PUT /api/account/news", body: { wanted: true } });
        await user.click(news);
        await waitFor(() => expect(news).not.toBeChecked());
    });

    test("they can be chosen when registering", async () => {
        const api = fakeApi();
        const user = open("/register");
        await user.type(await screen.findByLabelText("Email"), "ada@example.com");
        await user.type(screen.getByLabelText("Password"), "Passw0rd!");
        await user.click(screen.getByRole("checkbox", { name: /emails about offers/ }));
        await user.click(screen.getByRole("button", { name: "Create account" }));

        await screen.findByRole("button", { name: "Sign out" });
        expect(api.requests.find(r => r.call === "POST /api/auth/register")!.body).toMatchObject({ wantsNews: true });
    });

    test("the link in such an email ends them after a click, without a sign-in", async () => {
        const api = fakeApi();
        const user = open("/unsubscribe#key=RIGHT");
        const stop = await screen.findByRole("button", { name: "Stop these emails" });
        expect(api.calls()).not.toContain("POST /api/account/news/stop");

        await user.click(stop);
        expect(await screen.findByText(/You get no more emails about offers/)).toBeVisible();
    });

    test("a wrong or cut off link says so", async () => {
        fakeApi();
        const user = open("/unsubscribe#key=OLD");
        await user.click(await screen.findByRole("button", { name: "Stop these emails" }));
        expect(await screen.findByRole("alert")).toHaveTextContent("This link does not work.");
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
        await user.click(screen.getByRole("button", { name: "Continue" }));
    }

    async function placeOrder(user: ReturnType<typeof userEvent.setup>) {
        await screen.findByRole("heading", { name: "Delivery and payment" });
        await user.click(screen.getByRole("button", { name: "Continue" }));
        await user.click(await screen.findByRole("button", { name: "Place order" }));
    }

    test("a guest orders without an account", async () => {
        const api = fakeApi();
        const user = open("/");

        await goToCheckout(user);
        await user.click(await screen.findByRole("button", { name: "Continue as guest" }));
        await user.type(await screen.findByLabelText("Email"), "guest@example.com");
        await fillIn(user);
        await placeOrder(user);

        expect(await screen.findByText(/Your order number is 42/)).toBeVisible();
        const order = api.requests.find(r => r.call === "POST /api/orders")!;
        expect(order.token).toBeNull();
        expect(order.body).toMatchObject({ email: "guest@example.com", city: "Athens", expectedTotal: 19.99 });
    });

    test("the last step shows the choices, and going back keeps what was typed", async () => {
        const api = fakeApi();
        const user = open("/");

        await goToCheckout(user);
        await user.click(await screen.findByRole("button", { name: "Continue as guest" }));
        await user.type(await screen.findByLabelText("Email"), "guest@example.com");
        await fillIn(user);
        await user.click(await screen.findByLabelText("Next day, €5.00"));
        await user.click(screen.getByLabelText("Cash on delivery"));
        await waitFor(() => expect(api.requests.at(-1)?.body).toMatchObject({ delivery: "Express", payment: "CashOnDelivery" }));
        await user.click(screen.getByRole("button", { name: "Continue" }));

        expect(await screen.findByText(/1 Main St/)).toBeVisible();
        expect(screen.getByText("Cash on delivery")).toBeVisible();
        expect(screen.getAllByText("Next-day delivery").length).toBeGreaterThan(1); // with the address and in the total
        expect(screen.getByText("Total €24.99")).toBeVisible();
        expect(screen.getByText("Review", { selector: "[aria-current=step]" })).toBeVisible();

        await user.click(screen.getByRole("link", { name: "Change address" }));
        expect(await screen.findByLabelText("City")).toHaveValue("Athens");
    });

    test("a signed-in customer starts with the address", async () => {
        fakeApi();
        const user = open("/");
        await goToCheckout(user);
        await user.click(await screen.findByRole("link", { name: "Sign in to your account" }));
        await signIn(user);

        expect(await screen.findByText("Address", { selector: "[aria-current=step]" })).toBeVisible();
        expect(screen.queryByRole("button", { name: "Continue as guest" })).toBeNull();
        expect(screen.queryByRole("button", { name: "Place order" })).toBeNull();
    });

    test("a customer signs in on the way to the checkout and orders", async () => {
        const api = fakeApi();
        const user = open("/");

        await goToCheckout(user);
        await user.click(await screen.findByRole("link", { name: "Sign in to your account" }));
        await signIn(user);
        expect(await screen.findByLabelText("First name")).toBeVisible();
        expect(screen.getByLabelText("Email")).toHaveValue("ada@example.com");
        await fillIn(user);
        await placeOrder(user);

        expect(await screen.findByText(/Your order number is 42/)).toBeVisible();
        expect(screen.getByRole("link", { name: "Cart, 0 items" })).toBeVisible();
        const order = api.requests.find(r => r.call === "POST /api/orders")!;
        expect(order.token).toBe("Bearer token-1");
        expect(order.body).toMatchObject({ cartId: "cart-1", expectedTotal: 19.99, expectedAmountDue: 19.99, firstName: "Ada", addressLine1: "1 Main St", country: "Greece" });
    });

    test("an order the server refuses says why and keeps what was typed", async () => {
        const api = fakeApi({ "POST /orders": () => [400, { detail: "The price of your cart has changed." }] });
        const user = open("/");

        await goToCheckout(user);
        await user.click(await screen.findByRole("link", { name: "Sign in to your account" }));
        await signIn(user);
        await fillIn(user);
        await placeOrder(user);

        expect(await screen.findByRole("alert")).toHaveTextContent("The price of your cart has changed.");
        // Shows the new price.
        await waitFor(() => expect(api.calls().at(-1)).toBe("GET /api/carts/cart-1"));
        await user.click(screen.getByRole("link", { name: "Change address" }));
        expect(await screen.findByLabelText("City")).toHaveValue("Athens");
    });

    test("an expired sign-in asks to sign in again", async () => {
        fakeApi({ "POST /orders": () => [401] });
        const user = open("/");

        await goToCheckout(user);
        await user.click(await screen.findByRole("link", { name: "Sign in to your account" }));
        await signIn(user);
        await fillIn(user);
        await placeOrder(user);

        expect(await screen.findByText("Please sign in again to continue.")).toBeVisible();
        expect(screen.getByRole("link", { name: "Cart, 1 item" })).toBeVisible();
    });

    describe("after more than an hour", () => {
        afterEach(() => vi.restoreAllMocks());
        const laterBy = (minutes: number) => {
            const now = Date.now() + minutes * 60_000;
            vi.spyOn(Date, "now").mockReturnValue(now);
        };

        test("the customer stays signed in", async () => {
            const api = fakeApi();
            const user = open("/account");
            await signIn(user);
            await screen.findByText("FRIEND22");

            laterBy(61);
            await user.type(screen.getByLabelText("Birthday"), "1990-05-17");
            await user.click(screen.getByRole("button", { name: "Save birthday" }));

            await waitFor(() => expect(api.requests.at(-1)!.call).toBe("PUT /api/account/birthday"));
            expect(api.requests.at(-1)!.token).toBe("Bearer token-2");
            expect(api.requests.find(r => r.call === "POST /api/auth/refresh")!.body).toEqual({ refreshToken: "refresh-1" });
        });

        test("reloading the page renews the sign-in once, however many requests need it", async () => {
            const api = fakeApi();
            const user = open("/account");
            await signIn(user);
            await screen.findByText("FRIEND22");
            localStorage.setItem("cart", "cart-1");
            cleanup();

            laterBy(61);
            open("/account");

            expect(await screen.findByText("FRIEND22")).toBeVisible();
            await waitFor(() => expect(api.requests.at(-1)!.token).toBe("Bearer token-2"));
            expect(api.calls().filter(c => c === "POST /api/auth/refresh")).toHaveLength(1);
        });

        test("a refused renewal asks to sign in again", async () => {
            fakeApi({ "POST /auth/refresh": () => [401], "PUT /account/birthday": () => [401] });
            const user = open("/account");
            await signIn(user);
            await screen.findByText("FRIEND22");

            laterBy(61);
            await user.type(screen.getByLabelText("Birthday"), "1990-05-17");
            await user.click(screen.getByRole("button", { name: "Save birthday" }));

            expect(await screen.findByRole("heading", { name: "Sign in" })).toBeVisible();
        });
    });

    test("a forgotten password can be replaced", async () => {
        const api = fakeApi();
        const user = open("/sign-in");

        await user.click(await screen.findByRole("link", { name: "Forgot your password?" }));
        await user.type(await screen.findByLabelText("Email"), "ada@example.com");
        await user.click(screen.getByRole("button", { name: "Send link" }));
        expect(await screen.findByText(/If ada@example.com has an account/)).toBeVisible();
        expect(api.requests.at(-1)).toMatchObject({ call: "POST /api/auth/forgot-password", body: { email: "ada@example.com" } });
        cleanup();

        // The link in the email.
        open("/reset-password#email=ada%40example.com&code=a%2Bb%3D");
        await user.type(await screen.findByLabelText("New password"), "N3w-Passw0rd!");
        await user.click(screen.getByRole("button", { name: "Save password" }));

        expect(await screen.findByText("Your password is changed. Sign in with the new one.")).toBeVisible();
        expect(api.requests.at(-1)).toMatchObject({
            call: "POST /api/auth/reset-password", body: { email: "ada@example.com", code: "a+b=", password: "N3w-Passw0rd!" },
        });
    });

    test("a reset link without a code says what to do", async () => {
        fakeApi();
        open("/reset-password");

        expect(await screen.findByText(/This link is not complete/)).toBeVisible();
        expect(screen.getByRole("heading", { level: 1, name: "Choose a new password" })).toBeVisible();
        expect(document.title).toBe("Choose a new password - Asp Core E-shop");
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

    test("signing in adds the visitor's cart to the saved one", async () => {
        const api = fakeApi({}, [1, 11]);
        const user = open("/");
        await user.click(await screen.findByRole("button", addTee));
        await user.click(await screen.findByRole("link", { name: "Sign in" }));
        await signIn(user);

        expect(await screen.findByRole("link", { name: "Cart, 3 items" })).toBeVisible();
        const merge = api.requests.find(r => r.call === "POST /api/carts/mine")!;
        expect(merge).toMatchObject({ body: { cartId: "cart-1" }, token: "Bearer token-1" });
        await user.click(await screen.findByRole("button", addTee));
        await waitFor(() => expect(api.calls()).toContain("POST /api/carts/saved-1/items"));
    });

    test("goes on with the cart that the server changed, if it has another id", async () => {
        sessionStorage.setItem("session", JSON.stringify({ email: "ada@example.com", accessToken: "token-1", refreshToken: "refresh-1", expiresAt: Date.now() + 3_600_000 }));
        localStorage.setItem("cart", "moved-1");
        const saved = { ...emptyCart, id: "cart-1" };
        const api = fakeApi({ "GET /carts/moved-1": () => [200, { ...emptyCart, id: "moved-1" }], "POST /carts/moved-1/items": () => [200, saved] });
        const user = open("/");

        await user.click(await screen.findByRole("button", addTee));
        await waitFor(() => expect(localStorage.getItem("cart")).toBe("cart-1"));
        await user.click(await screen.findByRole("button", addTee));

        await waitFor(() => expect(api.calls()).toContain("POST /api/carts/cart-1/items"));
    });

    test("registering keeps the visitor's cart", async () => {
        const api = fakeApi();
        const user = open("/");
        await user.click(await screen.findByRole("button", addTee));
        cleanup();
        open("/register");
        await user.type(await screen.findByLabelText("Email"), "ada@example.com");
        await user.type(screen.getByLabelText("Password"), "Passw0rd!");
        await user.click(screen.getByRole("button", { name: "Create account" }));

        await screen.findByRole("button", { name: "Sign out" });
        expect(screen.getByRole("link", { name: "Cart, 1 item" })).toBeVisible();
        expect(api.requests.find(r => r.call === "POST /api/carts/mine")!.body).toEqual({ cartId: "cart-1" });
    });

    test("without a cart of its own the browser gets the saved one", async () => {
        const api = fakeApi({}, [1]);
        const user = open("/sign-in");
        await signIn(user);

        expect(await screen.findByRole("link", { name: "Cart, 1 item" })).toBeVisible();
        expect(api.requests.find(r => r.call === "POST /api/carts/mine")!.body).toEqual({ cartId: null });
    });

    test("signing out leaves the cart with the account", async () => {
        fakeApi({}, [1]);
        const user = open("/sign-in");
        await signIn(user);
        await screen.findByRole("link", { name: "Cart, 1 item" });

        await user.click(screen.getByRole("button", { name: "Sign out" }));

        expect(await screen.findByRole("link", { name: "Cart, 0 items" })).toBeVisible();
        expect(localStorage.getItem("cart")).toBeNull();
    });

    test("signing out also ends the session on the server", async () => {
        const api = fakeApi();
        const user = open("/sign-in");
        await signIn(user);

        await user.click(await screen.findByRole("button", { name: "Sign out" }));

        await waitFor(() => expect(api.requests.find(r => r.call === "POST /api/auth/logout")?.token).toBe("Bearer token-1"));
    });

    test("signing out works when the server cannot be reached", async () => {
        const api = fakeApi({ "POST /auth/logout": () => { throw new TypeError("Failed to fetch"); } });
        const user = open("/sign-in");
        await signIn(user);

        await user.click(await screen.findByRole("button", { name: "Sign out" }));

        expect(await screen.findByRole("link", { name: "Sign in" })).toBeVisible();
        expect(sessionStorage.getItem("session")).toBeNull();
        expect(api.calls()).toContain("POST /api/auth/logout");
    });

    test("when the carts cannot be merged, signing in can be tried again", async () => {
        let failures = 1;
        const answers = { "POST /carts/mine": () => [500] as [number] };
        fakeApi(new Proxy(answers, { get: (all, key: string) => key in all && failures-- <= 0 ? undefined : all[key as keyof typeof all] }));
        const user = open("/sign-in");
        await signIn(user);
        expect(await screen.findByRole("alert")).toBeVisible();
        expect(screen.queryByRole("button", { name: "Sign out" })).toBeNull();

        await user.click(screen.getByRole("button", { name: "Sign in" }));

        expect(await screen.findByRole("button", { name: "Sign out" })).toBeVisible();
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
        expect(screen.getByText("At least 10 characters")).toHaveAttribute("data-met", "false");

        await user.clear(screen.getByLabelText("Password"));
        await user.type(screen.getByLabelText("Password"), "Correct-Horse-7-Battery");
        expect(await screen.findByText(/^Strong/)).toBeVisible();
        expect(screen.getByText("An upper-case letter")).toHaveAttribute("data-met", "true");
    });

    test("a password made from the email address is rated lower", async () => {
        fakeApi();
        const user = open("/register");
        await user.type(await screen.findByLabelText("Password"), "Kalliopi.Demou7");
        const score = async () => ["Very weak", "Weak", "Fair", "Good", "Strong"]
            .indexOf((await screen.findByText(/^(Very weak|Weak|Fair|Good|Strong)\./)).textContent!.split(".")[0]!);
        const before = await score();

        await user.type(screen.getByLabelText("Email"), "kalliopi.demou@example.com");

        await waitFor(async () => expect(await score()).toBeLessThan(before));
    });
});
