import { act, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router";
import { afterEach, describe, expect, test, vi } from "vitest";
import { App } from "../src/App";
import { fakeApi } from "./fakeApi";
import { widen } from "./setup";

function open(address: string) {
    render(<MemoryRouter initialEntries={[address]}><App /></MemoryRouter>);
    return userEvent.setup();
}

const product = (id: number, title: string, brand: string, price: number, offerPrice: number | null = null) =>
    ({ id, title, brand, price, offerPrice, picture: `/p${id}.svg` });
const lite = product(3, "Helios Lite", "Helios", 249, 219), mini = product(5, "Helios Slate Mini", "Helios", 329, 289);
const home = (parts: object) => ({ "GET /home": (): [number, unknown] => [200, { departments: [], offers: [], featured: [], ...parts }] });

const session = { email: "ada@example.com", accessToken: "token-1", refreshToken: "refresh-1", expiresAt: Date.now() + 3_600_000 };

describe("front page", () => {
    test("shows each department with its categories", async () => {
        fakeApi();
        open("/");

        const panel = within((await screen.findByRole("heading", { name: "Clothing" })).closest("section")!);
        expect(panel.getByRole("link", { name: "Shoes" })).toHaveAttribute("href", "/category/2");
        expect(panel.getByRole("link", { name: "See all in Clothing" })).toHaveAttribute("href", "/category/1");
    });

    test("opens with the two best offers, by name and price", async () => {
        fakeApi(home({ offers: [mini, lite, product(6, "Third", "Other", 10, 9)] }));
        open("/");

        const title = await screen.findByRole("heading", { level: 1 });
        expect(title).toHaveTextContent("€30 to €40 off two Helios products");
        const hero = within(title.closest("section")!);
        expect(hero.getByRole("link", { name: "Helios Slate Mini €289.00 instead of €329.00" })).toHaveAttribute("href", "/product/5");
        expect(hero.getByRole("link", { name: "Helios Lite €219.00 instead of €249.00" })).toHaveAttribute("href", "/product/3");
        expect(hero.queryByText(/Third/)).toBeNull();
    });

    test.each([
        ["one offer", [lite], "€30 off Helios Lite"],
        ["the same saving twice", [lite, product(7, "Pelagos Tee", "Pelagos", 40, 10)], "€30 off two products"],
        ["cents", [product(8, "Mouse", "Northwind", 10, 7.5)], "€2.50 off Mouse"],
    ])("the headline fits %s", async (_, offers, text) => {
        fakeApi(home({ offers }));
        open("/");

        expect(await screen.findByRole("heading", { level: 1 })).toHaveTextContent(text);
    });

    test("without offers it starts with the departments", async () => {
        fakeApi();
        open("/");

        await screen.findByRole("region", { name: "Featured products" });
        expect(screen.queryByRole("region", { name: "On offer" })).toBeNull();
        expect(screen.queryByText(/ off /)).toBeNull();
        expect(screen.getByRole("heading", { level: 1, name: "Asp Core E-shop" })).toBeInTheDocument();
    });

    test("a discount in percent is rounded down", async () => {
        // 12.9% and less than 1%.
        fakeApi(home({ offers: [product(1, "Nearly thirteen", "A", 1000, 871), product(2, "Hardly any", "A", 1000, 999)] }));
        open("/");

        const row = within(await screen.findByRole("region", { name: "On offer" }));
        expect(row.getByText("−12%")).toBeVisible();
        expect(row.getAllByText(/%/)).toHaveLength(1);
    });

    test("visitors are invited to sign in", async () => {
        fakeApi();
        open("/");

        const panel = within((await screen.findByRole("heading", { name: "Sign in for more" })).closest("section")!);
        expect(panel.getByRole("link", { name: "Sign in to your account" })).toHaveAttribute("href", "/sign-in");
        expect(panel.getByRole("link", { name: "Create an account" })).toHaveAttribute("href", "/register");
    });

    test("customers see their points and credit", async () => {
        sessionStorage.setItem("session", JSON.stringify(session));
        const api = fakeApi();
        open("/");

        const panel = within((await screen.findByRole("heading", { name: "Your points and credit" })).closest("section")!);
        expect(await panel.findByText("120")).toBeVisible();
        expect(panel.getByText("€8.00")).toBeVisible();
        expect(panel.getByRole("link", { name: "See your benefits" })).toHaveAttribute("href", "/account");
        expect(screen.queryByText("Sign in for more")).toBeNull();
        expect(api.requests.find(r => r.call === "GET /api/account")!.token).toBe("Bearer token-1");
    });

    test("somebody whose sign-in has ended is a visitor again", async () => {
        sessionStorage.setItem("session", JSON.stringify(session));
        fakeApi({ "GET /account": () => [401] });
        open("/");

        expect(await screen.findByRole("heading", { name: "Sign in for more" })).toBeVisible();
        expect(screen.getByRole("link", { name: "Sign in" })).toBeVisible();
    });

    test("when it cannot be loaded, trying again can fix it", async () => {
        let failing = true;
        fakeApi({ "GET /home": () => failing ? [500] : [200, { departments: [], offers: [lite], featured: [] }] });
        const user = open("/");

        const retry = await screen.findByRole("button", { name: "Try again" });
        failing = false;
        await user.click(retry);

        expect(await screen.findByRole("region", { name: "On offer" })).toBeVisible();
    });
});

describe("a row of products", () => {
    afterEach(() => { vi.restoreAllMocks(); Reflect.deleteProperty(Element.prototype, "scrollBy"); });

    /** jsdom has no layout: a window of 300 px on 750 px of products. */
    function giveSizes() {
        vi.spyOn(Element.prototype, "scrollWidth", "get").mockReturnValue(750);
        vi.spyOn(Element.prototype, "clientWidth", "get").mockReturnValue(300);
        Element.prototype.scrollBy = function (this: Element, options: ScrollToOptions) {
            this.scrollLeft = Math.max(0, Math.min(450, this.scrollLeft + options.left!));
            this.dispatchEvent(new Event("scroll"));
        } as Element["scrollBy"];
    }

    test("can be moved with the keyboard, until its end", async () => {
        giveSizes();
        fakeApi();
        const user = open("/");
        const row = within(await screen.findByRole("region", { name: "Featured products" }));
        const back = await row.findByRole("button", { name: "Previous products" }), on = row.getByRole("button", { name: "Next products" });
        expect(back).toHaveAttribute("aria-disabled", "true");
        expect(on).not.toHaveAttribute("aria-disabled");

        on.focus();
        await user.keyboard("{Enter}");
        expect(back).not.toHaveAttribute("aria-disabled");
        await user.keyboard("{Enter}");

        // It keeps the focus, so that the keyboard does not start again at the top of the page.
        expect(on).toHaveAttribute("aria-disabled", "true");
        expect(on).toHaveFocus();
        await user.click(back);
        await user.click(back);
        expect(back).toHaveAttribute("aria-disabled", "true");
    });

    test("has no buttons when everything fits", async () => {
        fakeApi();
        open("/");

        const row = within(await screen.findByRole("region", { name: "Featured products" }));
        expect(row.getByRole("link", { name: "Aurora One" })).toBeVisible();
        expect(row.queryByRole("button", { name: "Next products" })).toBeNull();
    });
});

describe("header", () => {
    test("a search can stay within a department, which is kept with the text", async () => {
        const api = fakeApi();
        const user = open("/");

        await user.selectOptions(await screen.findByRole("combobox", { name: "Department" }), await screen.findByRole("option", { name: "Clothing" }));
        await user.type(screen.getByRole("combobox", { name: "Search products" }), "tee{Enter}");

        expect(await screen.findByRole("heading", { name: "Results for “tee”" })).toBeVisible();
        expect(screen.getByText(/in Clothing/)).toBeVisible();
        expect(api.calls()).toEqual(expect.arrayContaining(["GET /api/products?q=tee&categoryId=1", "GET /api/filters?categoryId=1"]));
        expect(screen.getByRole("combobox", { name: "Department" })).toHaveDisplayValue("Clothing");
        expect(screen.getByRole("combobox", { name: "Search products" })).toHaveValue("tee");
    });

    test("a department without a text opens the department", async () => {
        fakeApi();
        const user = open("/");

        await user.selectOptions(await screen.findByRole("combobox", { name: "Department" }), await screen.findByRole("option", { name: "Clothing" }));
        await user.click(screen.getByRole("button", { name: "Search" }));

        expect(await screen.findByRole("heading", { level: 1, name: "Clothing" })).toBeVisible();
    });

    test("a department chosen without a search is forgotten on the front page", async () => {
        fakeApi();
        const user = open("/");
        await user.selectOptions(await screen.findByRole("combobox", { name: "Department" }), await screen.findByRole("option", { name: "Clothing" }));
        await user.click(screen.getByRole("button", { name: "Search" }));
        await screen.findByRole("heading", { level: 1, name: "Clothing" });

        await user.click(within(screen.getByRole("banner")).getByRole("link", { name: "Asp Core E-shop" }));

        await screen.findByRole("region", { name: "Featured products" });
        expect(screen.getByRole("combobox", { name: "Department" })).toHaveDisplayValue("All");
    });

    test.each(["x", "99"])("an unknown department in the address (%s) does not lead to a missing page", async category => {
        fakeApi({ "GET /filters": () => [200, []] });
        const user = open(`/products?category=${category}`);
        await screen.findByRole("option", { name: "Clothing" });

        await user.click(screen.getByRole("button", { name: "Search" }));

        expect(await screen.findByRole("heading", { level: 1, name: "All products" })).toBeVisible();
    });

    test("links of the strip that do not fit cannot be reached with the keyboard", async () => {
        const category = (id: number, title: string) => ({ id, title, children: [] });
        fakeApi({ "GET /categories": () => [200, [category(1, "First"), category(2, "Second"), category(3, "Third")]] });
        // jsdom has no layout: from this one on they are in a second line, which is cut off.
        let wrapped = "Third";
        const top = vi.spyOn(HTMLElement.prototype, "offsetTop", "get").mockImplementation(function (this: HTMLElement) {
            const all = [...this.parentElement!.children].map(e => e.textContent);
            return all.includes(wrapped) && all.indexOf(this.textContent) >= all.indexOf(wrapped) ? 40 : 0;
        });
        open("/cart");

        const strip = within(await screen.findByRole("navigation", { name: "Departments" }));
        const hidden = async () => (await strip.findAllByRole("link")).filter(l => l.closest("[inert]")).map(l => l.textContent);
        expect(await hidden()).toEqual(["Third"]);
        wrapped = "Second";
        fireEvent(window, new Event("resize"));
        expect(await hidden()).toEqual(["Second", "Third"]);
        wrapped = "";
        fireEvent(window, new Event("resize"));
        expect(await hidden()).toEqual([]);
        top.mockRestore();
    });

    test("the strip leads to the categories below the departments", async () => {
        const category = (id: number, title: string, children: unknown[] = []) => ({ id, title, children });
        fakeApi({ "GET /categories": () => [200, [
            category(1, "Electronics", [category(2, "Phones", [category(3, "Smartphones")]), category(4, "Computers")]), category(5, "Gift cards"),
        ]] });
        open("/cart");

        const strip = within(await screen.findByRole("navigation", { name: "Departments" }));
        expect((await strip.findAllByRole("link")).map(l => `${l.textContent} ${l.getAttribute("href")}`))
            .toEqual(["Phones /category/2", "Computers /category/4", "Gift cards /category/5"]);
    });

    test("the checkout keeps only the name and the cart", async () => {
        fakeApi();
        const user = open("/products");
        await user.click(await screen.findByRole("button", { name: "Add Pelagos Logo Tee to cart" }));
        await user.click(await screen.findByRole("link", { name: "Cart, 1 item" }));
        await user.click(await screen.findByRole("link", { name: "Check out" }));
        await screen.findByRole("heading", { name: "Checkout" });

        const header = within(screen.getByRole("banner"));
        expect(header.getAllByRole("link").map(l => l.getAttribute("href"))).toEqual(["/", "/cart"]);
        expect(header.queryByRole("search")).toBeNull();
        expect(header.queryByRole("button")).toBeNull();
        expect(within(screen.getByRole("contentinfo")).queryByRole("link")).toBeNull();
    });
});

describe("old addresses", () => {
    test.each([
        ["/?q=tee", "GET /api/products?q=tee"],
        ["/?attribute=Black&attribute=Red&page=2", "GET /api/products?attribute=Black&attribute=Red&page=2"],
        ["/?page=2", "GET /api/products?page=2"],
    ])("%s leads to the list with the same values", async (address, call) => {
        const api = fakeApi();
        open(address);

        await screen.findByRole("region", { name: "Products" });
        await waitFor(() => expect(api.calls()).toContain(call));
        expect(api.calls()).not.toContain("GET /api/home");
    });

    test("a department that is no number is ignored", async () => {
        const api = fakeApi();
        open("/products?q=tee&category=x");

        await waitFor(() => expect(api.calls()).toContain("GET /api/products?q=tee"));
    });
});

describe("list", () => {
    test("says how many products there are and which page this is", async () => {
        fakeApi();
        open("/products?page=2");

        expect(await screen.findByText("30 products, page 2 of 3")).toBeVisible();
    });

    test("beyond the last page it does not claim to be one of the pages", async () => {
        fakeApi();
        open("/products?page=5");

        expect(await screen.findByText("30 products")).toBeVisible();
        expect(screen.getByText("There is no page 5.")).toBeVisible();
        expect(screen.queryByText(/5 of 3/)).toBeNull();
    });

    test("a department has the filters of the categories below it", async () => {
        fakeApi();
        open("/category/1");

        expect(await screen.findByRole("checkbox", { name: "Red" })).toBeInTheDocument();
    });

    test("a chosen filter can be taken away where there are no filters", async () => {
        const api = fakeApi({ "GET /filters": () => [200, []], "GET /brands": () => [200, []] });
        const user = open("/category/2?attribute=Red");

        await user.click(await screen.findByRole("button", { name: "Clear filters" }));

        await waitFor(() => expect(api.calls().at(-1)).toBe("GET /api/products?categoryId=2"));
        expect(screen.queryByRole("region", { name: "Filters" })).toBeNull();
    });

    test("the dialog with the filters closes when there is room for them beside the products", async () => {
        fakeApi();
        const user = open("/products");
        await user.click(await screen.findByRole("button", { name: "Filters" }));
        expect(screen.getByRole("dialog", { name: "Filters" })).toBeVisible();

        act(widen);

        expect(screen.queryByRole("dialog")).toBeNull();
    });

    test("on a phone the filters are in a dialog", async () => {
        const api = fakeApi();
        const user = open("/products");

        await user.click(await screen.findByRole("button", { name: "Filters" }));
        const dialog = within(screen.getByRole("dialog", { name: "Filters" }));
        await user.click(dialog.getByRole("checkbox", { name: "Red" }));
        await waitFor(() => expect(api.calls()).toContain("GET /api/products?attribute=Red"));
        await user.click(await dialog.findByRole("button", { name: "Show 30 products" }));

        expect(screen.queryByRole("dialog")).toBeNull();
        expect(screen.getByRole("button", { name: "Filters (1)" })).toHaveFocus();
    });

    test("all filters can be taken away at once", async () => {
        const api = fakeApi();
        const user = open("/products?q=tee&attribute=Red&attribute=Black&page=2");

        await user.click(await screen.findByRole("button", { name: "Clear filters" }));

        await waitFor(() => expect(api.calls().at(-1)).toBe("GET /api/products?q=tee"));
        expect(screen.queryByRole("button", { name: "Clear filters" })).toBeNull();
    });
});

describe("product page", () => {
    test("adds the chosen quantity with one request", async () => {
        const api = fakeApi();
        const user = open("/product/1");

        const quantity = await screen.findByRole("combobox", { name: "Quantity" });
        expect(within(quantity).getAllByRole("option").map(o => o.textContent)).toEqual(["1", "2", "3", "4", "5", "6", "7", "8", "9", "10"]);
        await user.selectOptions(quantity, "3");
        await user.click(screen.getByRole("button", { name: "Add to cart" }));

        expect(await screen.findByRole("link", { name: "Cart, 3 items" })).toBeVisible();
        const added = api.requests.filter(r => r.call === "POST /api/carts/cart-1/items");
        expect(added.map(r => r.body)).toEqual([{ productId: 1, quantity: 3 }]);
    });

    test("shows the way to it, what it saves and what delivery costs", async () => {
        fakeApi({ "GET /products/1": () => [200, {
            ...product(1, "Aurora One", "Aurora", 699, 599), description: null, pictures: ["/a.svg"], features: [], related: [], categoryId: 2,
            deliveryOptions: [{ method: "Standard", cost: 4.9 }, { method: "Express", cost: 9.9 }],
        }] });
        open("/product/1");

        const path = within(await screen.findByRole("navigation", { name: "Path" }));
        expect((await path.findAllByRole("link")).map(l => `${l.textContent} ${l.getAttribute("href")}`)).toEqual(["Clothing /category/1", "Shoes /category/2"]);
        expect(screen.getByText("You save €100.00")).toBeVisible();
        expect(screen.getByText("Standard delivery €4.90")).toBeVisible();
        expect(screen.getByText("Next-day delivery €9.90")).toBeVisible();
        expect(screen.queryByRole("button", { name: /Show picture/ })).toBeNull();
    });
});

describe("cart and checkout", () => {
    test("a product is taken out of the cart with one request, however many there are", async () => {
        const api = fakeApi();
        const user = open("/product/1");
        await user.selectOptions(await screen.findByRole("combobox", { name: "Quantity" }), "4");
        await user.click(screen.getByRole("button", { name: "Add to cart" }));
        await user.click(await screen.findByRole("link", { name: "Cart, 4 items" }));

        const line = (await screen.findByRole("link", { name: "Aurora One" })).closest("li")!;
        expect(line.querySelector("img")).toHaveAttribute("src", "/images/demo/aurora-one.svg");
        await user.click(screen.getByRole("button", { name: "Remove Aurora One" }));

        expect(await screen.findByText("Your cart is empty.")).toBeVisible();
        expect(api.calls().at(-1)).toBe("DELETE /api/carts/cart-1/items/1?quantity=4");
    });

    test("every step of the checkout shows what is being bought", async () => {
        fakeApi();
        const user = open("/products");
        await user.click(await screen.findByRole("button", { name: "Add Pelagos Logo Tee to cart" }));
        await user.click(await screen.findByRole("link", { name: "Cart, 1 item" }));
        await user.click(await screen.findByRole("link", { name: "Check out" }));

        const inSummary = async () => within(await screen.findByRole("region", { name: "Your order" })).getByText("Pelagos Logo Tee");
        expect(await inSummary()).toBeVisible();
        await user.click(screen.getByRole("button", { name: "Continue as guest" }));
        for (const label of ["First name", "Last name", "Address", "Zip code", "City", "Country"]) await user.type(await screen.findByLabelText(label), "x");
        await user.type(screen.getByLabelText("Email"), "a@example.com");
        expect(await inSummary()).toBeVisible();
        await user.click(screen.getByRole("button", { name: "Continue" }));
        await screen.findByRole("heading", { name: "Delivery and payment" });
        expect(await inSummary()).toBeVisible();
        await user.click(screen.getByRole("button", { name: "Continue" }));
        await screen.findByRole("heading", { name: "Check your order" });
        expect(await inSummary()).toBeVisible();
    });
});
