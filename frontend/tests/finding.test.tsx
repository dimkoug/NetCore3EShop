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

const lists = (api: ReturnType<typeof fakeApi>) => api.calls().filter(c => c.startsWith("GET /api/products"));

describe("sorting", () => {
    test("keeps the search and starts again at the first page", async () => {
        const api = fakeApi();
        const user = open("/products?attribute=Red&page=2");

        await user.selectOptions(await screen.findByRole("combobox", { name: "Sort by" }), "Price: low to high");
        await waitFor(() => expect(lists(api).at(-1)).toBe("GET /api/products?attribute=Red&sort=priceUp"));

        await user.selectOptions(screen.getByRole("combobox", { name: "Sort by" }), "Recommended");
        await waitFor(() => expect(lists(api).at(-1)).toBe("GET /api/products?attribute=Red"));
    });

    test("a new search keeps nothing of the old list", async () => {
        const api = fakeApi();
        const user = open("/products?sort=newest&brand=7");

        await user.type(await screen.findByRole("combobox", { name: "Search products" }), "tee{Enter}");

        await waitFor(() => expect(lists(api).at(-1)).toBe("GET /api/products?q=tee"));
    });

    test("is not offered when nothing was found", async () => {
        fakeApi();
        open("/products?q=nothing");

        await screen.findByText(/No products found/);
        expect(screen.queryByRole("combobox", { name: "Sort by" })).toBeNull();
    });
});

describe("filters", () => {
    test("brands are those of the category and can be combined", async () => {
        const api = fakeApi();
        const user = open("/category/2?page=2");

        const brands = within(await screen.findByRole("group", { name: "Brand" }));
        await user.click(brands.getByRole("checkbox", { name: "Aurora" }));
        await user.click(brands.getByRole("checkbox", { name: "Pelagos" }));

        await waitFor(() => expect(lists(api).at(-1)).toBe("GET /api/products?brand=7&brand=8&categoryId=2"));
        expect(api.calls()).toContain("GET /api/brands?categoryId=2");
        await user.click(brands.getByRole("checkbox", { name: "Aurora" }));
        await waitFor(() => expect(lists(api).at(-1)).toBe("GET /api/products?brand=8&categoryId=2"));
    });

    test("a single brand is no choice, but the price is", async () => {
        fakeApi({ "GET /filters": () => [200, []], "GET /brands": () => [200, [{ id: 7, title: "Aurora" }]] });
        open("/category/2");

        expect(await screen.findByRole("group", { name: "Price" })).toBeInTheDocument();
        expect(screen.queryByRole("group", { name: "Brand" })).toBeNull();
    });

    test("prices are applied together and can be taken away", async () => {
        const api = fakeApi();
        const user = open("/products?sort=priceUp");

        const price = within(await screen.findByRole("group", { name: "Price" }));
        await user.type(price.getByRole("spinbutton", { name: "From €" }), "20");
        await user.type(price.getByRole("spinbutton", { name: "To €" }), "99.50");
        await user.click(price.getByRole("button", { name: "Apply" }));

        await waitFor(() => expect(lists(api).at(-1)).toBe("GET /api/products?sort=priceUp&minPrice=20&maxPrice=99.50"));
        expect(screen.getByRole("button", { name: "Filters (1)" })).toBeInTheDocument();

        await user.click(screen.getByRole("button", { name: "Clear filters" }));

        await waitFor(() => expect(lists(api).at(-1)).toBe("GET /api/products?sort=priceUp"));
        expect(within(screen.getByRole("group", { name: "Price" })).getByRole("spinbutton", { name: "From €" })).toHaveValue(null);
    });

    test("nonsense in the address is left out", async () => {
        const api = fakeApi();
        open("/products?sort=cheapest&minPrice=abc&maxPrice=-1&brand=x&brand=8");

        await screen.findByRole("combobox", { name: "Sort by" });
        expect(lists(api)).toEqual(["GET /api/products?brand=8"]);
    });
});

describe("suggestions", () => {
    const field = () => screen.findByRole("combobox", { name: "Search products" });

    test("appear while typing and lead to a product", async () => {
        const api = fakeApi();
        const user = open("/offers");

        await user.type(await field(), "auro");
        await user.click(await screen.findByRole("option", { name: /Aurora One/ }));

        expect(await screen.findByRole("heading", { level: 1, name: "Aurora One" })).toBeVisible();
        expect(screen.queryByRole("listbox")).toBeNull();
        // One request when the visitor pauses, not one for every letter.
        expect(lists(api).filter(c => c.includes("q="))).toEqual(["GET /api/products?q=auro&pageSize=6"]);
    });

    test("include categories, and stay within the chosen department", async () => {
        const api = fakeApi();
        const user = open("/offers");
        await user.selectOptions(await screen.findByRole("combobox", { name: "Department" }), await screen.findByRole("option", { name: "Clothing" }));

        await user.type(await field(), "shoe");
        await user.click(await screen.findByRole("option", { name: /Shoes/ }));

        expect(await screen.findByRole("heading", { level: 1, name: "Shoes" })).toBeVisible();
        expect(api.calls()).toContain("GET /api/products?q=shoe&pageSize=6&categoryId=1");
    });

    test("can be used with the keyboard", async () => {
        fakeApi();
        const user = open("/offers");
        const input = await field();

        await user.type(input, "pelagos");
        const option = await screen.findByRole("option", { name: /Pelagos Logo Tee/ });
        expect(input).toHaveAttribute("aria-expanded", "true");
        await user.keyboard("{ArrowDown}");
        expect(input).toHaveAttribute("aria-activedescendant", option.id);
        expect(option).toHaveAttribute("aria-selected", "true");

        await user.keyboard("{Escape}");
        expect(screen.queryByRole("listbox")).toBeNull();
        expect(input).toHaveValue("pelagos");

        await user.type(input, "{Enter}");
        expect(await screen.findByRole("heading", { name: "Results for “pelagos”" })).toBeVisible();
    });

    test("wait for three letters, because fewer would read the whole shop", async () => {
        const api = fakeApi();
        const user = open("/offers");

        await user.type(await field(), "au");
        await new Promise(done => setTimeout(done, 400));

        expect(lists(api).filter(c => c.includes("q="))).toEqual([]);
        expect(screen.queryByRole("listbox")).toBeNull();
    });

    test("close when the visitor goes on elsewhere, and a failure shows none", async () => {
        const failing = { on: false };
        fakeApi({ "GET /products": () => failing.on ? [500] : [200, { items: [{ id: 1, title: "Aurora One", brand: "Aurora", price: 1, offerPrice: null, picture: "/a.svg" }], totalCount: 1, page: 1, totalPages: 1 }] });
        const user = open("/offers");

        await user.type(await field(), "auro");
        await screen.findByRole("option", { name: /Aurora One/ });
        await user.tab();
        expect(screen.queryByRole("listbox")).toBeNull();

        failing.on = true;
        await user.type(await field(), "ra");
        await new Promise(done => setTimeout(done, 400));
        expect(screen.queryByRole("listbox")).toBeNull();
        expect(screen.queryByRole("alert")).toBeNull();
    });
});
