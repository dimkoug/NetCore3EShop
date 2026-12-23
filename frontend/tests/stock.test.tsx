import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router";
import { describe, expect, test } from "vitest";
import { App } from "../src/App";
import { fakeApi } from "./fakeApi";
import { fakeManageApi } from "./fakeManageApi";
import { openAsOwner } from "./openManage";

function open(address: string) {
    render(<MemoryRouter initialEntries={[address]}><App /></MemoryRouter>);
    return userEvent.setup();
}
const phone = { id: 1, title: "Aurora One", brand: "Aurora", price: 699, offerPrice: null, picture: "/a.svg" };
const page = (more: object) => ({ "GET /products/1": (): [number, unknown] => [200, { ...phone, description: null, pictures: ["/a.svg"], features: [], related: [], categoryId: 2, deliveryOptions: [], soldOut: false, left: null, ...more }] });

describe("customers", () => {
    test("cannot add what is sold out from a list", async () => {
        fakeApi({ "GET /products": () => [200, { items: [{ ...phone, soldOut: true }], totalCount: 1, page: 1, totalPages: 1 }] });
        open("/products");

        expect(await screen.findByText("Sold out")).toBeVisible();
        expect(screen.queryByRole("button", { name: "Add Aurora One to cart" })).toBeNull();
    });

    test("see on the product page that it is sold out", async () => {
        fakeApi(page({ soldOut: true }));
        open("/product/1");

        const buy = within(await screen.findByRole("region", { name: "Buy" }));
        expect(buy.getByText("Sold out")).toBeVisible();
        expect(buy.queryByRole("button")).toBeNull();
        expect(buy.queryByRole("combobox")).toBeNull();
    });

    test("see when few are left, and cannot choose more", async () => {
        fakeApi(page({ left: 3 }));
        open("/product/1");

        const buy = within(await screen.findByRole("region", { name: "Buy" }));
        expect(buy.getByText("Only 3 left")).toBeVisible();
        expect(buy.getAllByRole("option").map(o => o.textContent)).toEqual(["1", "2", "3"]);
    });

    test("see in the cart what stops their order", async () => {
        const line = { productId: 1, title: "Aurora One", price: 699, quantity: 3, subtotal: 2097 };
        const cart = (left: number) => ({
            id: "cart-1", lines: [{ ...line, left }], subtotal: 2097, offers: [], delivery: 0, total: 2097, creditUsed: 0, amountDue: 2097, pictures: {}, gifts: [], codes: [],
            deliveryMethod: "Standard", payment: "BankTransfer", useCredit: false, deliveryOptions: [], pointsOffers: [], points: null, credit: null,
        });
        localStorage.setItem("cart", "cart-1");
        fakeApi({ "GET /carts/cart-1": () => [200, cart(2)] });
        open("/cart");

        expect(await screen.findByText("Only 2 left. Take some away to order the rest.")).toBeVisible();
    });
});

describe("the owner", () => {
    const stock = async () => within(await screen.findByRole("region", { name: "Stock" }));

    test("starts to count a product, and corrects the number later", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/products/2");

        expect(await (await stock()).findByText("Not counted. It can always be ordered.")).toBeVisible();
        await user.type((await stock()).getByLabelText("Pieces in stock"), "12");
        await user.click((await stock()).getByRole("button", { name: "Save stock" }));

        expect(await (await stock()).findByText("12 in stock.")).toBeVisible();
        const field = (await stock()).getByLabelText("Pieces in stock");
        await user.clear(field);
        await user.type(field, "15");
        await user.click((await stock()).getByRole("button", { name: "Save stock" }));
        await waitFor(() => expect(api.sent("PUT /api/manage/products/2/stock")).toEqual([{ stock: 12, expected: null }, { stock: 15, expected: 12 }]));
        expect(await (await stock()).findByText("15 in stock.")).toBeVisible();
    });

    test("can stop counting with an empty field", async () => {
        const api = fakeManageApi();
        api.stored.products!.find(p => p.id === 2)!.stock = 4;
        const { user } = openAsOwner("/manage/products/2");

        expect(await (await stock()).findByText("4 in stock.")).toBeVisible();
        await user.clear((await stock()).getByLabelText("Pieces in stock"));
        await user.click((await stock()).getByRole("button", { name: "Save stock" }));

        expect(await (await stock()).findByText("Not counted. It can always be ordered.")).toBeVisible();
        expect(api.sent("PUT /api/manage/products/2/stock")).toEqual([{ stock: null, expected: 4 }]);
    });

    test("is told when an order came in between, and sees the new number", async () => {
        const api = fakeManageApi();
        const product = api.stored.products!.find(p => p.id === 2)!;
        product.stock = 4;
        const { user } = openAsOwner("/manage/products/2");
        expect(await (await stock()).findByText("4 in stock.")).toBeVisible();
        product.stock = 3;

        await user.type((await stock()).getByLabelText("Pieces in stock"), "0");
        await user.click((await stock()).getByRole("button", { name: "Save stock" }));

        expect(await (await stock()).findByRole("alert")).toHaveTextContent("The stock has changed in the meantime.");
        expect(await (await stock()).findByText("3 in stock.")).toBeVisible();
    });

    test("sees the stock in the list", async () => {
        const api = fakeManageApi();
        api.stored.products!.find(p => p.id === 2)!.stock = 0;
        openAsOwner("/manage/products");

        expect(await screen.findByRole("row", { name: /Product 2 .*Sold out/ })).toBeVisible();
    });
});
