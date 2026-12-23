import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router";
import { expect, test } from "vitest";
import { App } from "../src/App";
import { fakeApi } from "./fakeApi";
import { fakeManageApi } from "./fakeManageApi";
import { openAsOwner } from "./openManage";

function open(address: string) {
    render(<MemoryRouter initialEntries={[address]}><App /></MemoryRouter>);
    return userEvent.setup();
}
const variant = (id: number, colour: string, size: string, soldOut = false) => ({
    id, title: `Tee ${colour} ${size}`, soldOut, values: [{ name: "Material", value: "Cotton" }, { name: "Colour", value: colour }, { name: "Size", value: size }],
});
const family = [variant(1, "Black", "M"), variant(2, "Black", "L"), variant(3, "Red", "M", true)];
const page = (id: number, variants: object[] = family) => (): [number, unknown] => [200, {
    id, title: `Tee ${id}`, brand: "Pelagos", price: 20, offerPrice: null, picture: "/a.svg", description: null, pictures: ["/a.svg"], features: [], related: [],
    boughtTogether: [], categoryId: 2, deliveryOptions: [], soldOut: false, left: null, rating: null, variants,
}];

test("the page offers what differs, and leads to the variant", async () => {
    fakeApi({ "GET /products/1": page(1), "GET /products/2": page(2), "GET /products/3": page(3) });
    const user = open("/product/1");

    const sizes = within(await screen.findByRole("group", { name: "Size" }));
    expect(screen.queryByRole("group", { name: "Material" })).toBeNull();
    expect(sizes.getByRole("link", { name: "M" })).toHaveAttribute("aria-current", "true");
    const colours = within(screen.getByRole("group", { name: "Colour" }));
    expect(colours.getAllByRole("link").map(l => l.textContent)).toEqual(["Black", "Red (sold out)"]);
    await user.click(sizes.getByRole("link", { name: "L" }));

    expect(await screen.findByRole("heading", { level: 1, name: "Tee 2" })).toBeVisible();
    // There is no red one in L, so red leads to the one that exists.
    expect(within(screen.getByRole("group", { name: "Colour" })).getByRole("link", { name: "Red (sold out)" })).toHaveAttribute("href", "/product/3");
});

test("variants without different features are chosen by title", async () => {
    fakeApi({ "GET /products/1": page(1, [{ id: 1, title: "Small box", soldOut: false, values: [] }, { id: 2, title: "Large box", soldOut: false, values: [] }]) });
    open("/product/1");

    const choice = within(await screen.findByRole("group", { name: "Variant" }));
    expect(choice.getByRole("link", { name: "Large box" })).toHaveAttribute("href", "/product/2");
});

test("a list leads to the choice instead of adding one of them", async () => {
    fakeApi({ "GET /products": () => [200, { items: [{ id: 1, title: "Tee", brand: "Pelagos", price: 20, offerPrice: null, picture: "/a.svg", soldOut: true, hasVariants: true }], totalCount: 1, page: 1, totalPages: 1 }] });
    open("/products");

    expect(await screen.findByRole("link", { name: "Choose Tee" })).toHaveAttribute("href", "/product/1");
    expect(screen.queryByRole("button", { name: "Add Tee to cart" })).toBeNull();
    expect(screen.queryByText("Sold out")).toBeNull();
});

test("the owner names the main product", async () => {
    const api = fakeManageApi();
    const { user } = openAsOwner("/manage/products/2");

    await user.type(await screen.findByLabelText("Variant of"), "Product 30");
    await user.click(await screen.findByRole("button", { name: "Product 30" }));
    await user.click(screen.getByRole("button", { name: "Save" }));

    await screen.findByText("“Product 2” is saved.");
    expect(api.sent("PUT /api/manage/products/2")).toMatchObject([{ variantOfId: 30 }]);
});
