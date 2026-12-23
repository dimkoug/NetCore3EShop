import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router";
import { describe, expect, test } from "vitest";
import { App } from "../src/App";
import { fakeApi } from "./fakeApi";
import { fakeManageApi } from "./fakeManageApi";
import { openAsOwner } from "./openManage";

function open(address: string, signedIn = true) {
    if (signedIn) sessionStorage.setItem("session", JSON.stringify({ email: "ada@example.com", accessToken: "token-1", refreshToken: "refresh-1", expiresAt: Date.now() + 3_600_000, roles: [] }));
    render(<MemoryRouter initialEntries={[address]}><App /></MemoryRouter>);
    return userEvent.setup();
}
const heading = (name: string) => screen.findByRole("heading", { level: 1, name });

describe("your orders", () => {
    test("are found from the account, with what was ordered and where it is", async () => {
        fakeApi();
        const user = open("/account");

        await user.click(await screen.findByRole("link", { name: "Your orders" }));

        await heading("Your orders");
        const [newest] = await screen.findAllByRole("article");
        expect(newest).toHaveTextContent(/Order 41.*Received.*22 December 2026.*Aurora One.*€703\.90/);
        await user.click(within(newest!).getByRole("link", { name: "Order 41" }));

        await heading("Order 41");
        expect(screen.getByText("Ada Lovelace <b>")).toBeVisible();
        expect(within(screen.getByRole("region", { name: "Products" })).getAllByRole("row").map(r => r.textContent)).toEqual(
            ["1 × Aurora One€699.00", "Delivery, standard€4.90", "Total€703.90", "To be paid by bank transfer€703.90"]);
    });

    test("one that was not sent can be cancelled, after asking", async () => {
        const api = fakeApi();
        const user = open("/account/orders/41");

        await user.click(await screen.findByRole("button", { name: "Cancel order" }));
        const dialog = within(screen.getByRole("dialog"));
        expect(api.calls().filter(c => c.startsWith("POST /api/account"))).toEqual([]);
        await user.click(dialog.getByRole("button", { name: "Cancel order" }));

        expect(await screen.findByText("Cancelled")).toBeVisible();
        expect(screen.queryByRole("dialog")).toBeNull();
        expect(screen.queryByRole("button", { name: "Cancel order" })).toBeNull();
    });

    test("one that arrived can be sent back, with a reason", async () => {
        const api = fakeApi();
        const user = open("/account/orders/40");

        await user.click(await screen.findByRole("button", { name: "Return order" }));
        const dialog = within(screen.getByRole("dialog"));
        await user.type(dialog.getByLabelText("Reason"), "Too large");
        await user.click(dialog.getByRole("button", { name: "Ask for a return" }));

        expect(await screen.findByText("Return requested")).toBeVisible();
        expect(api.requests.find(r => r.call === "POST /api/account/orders/40/return")?.body).toEqual({ reason: "Too large" });
    });

    test("an old one offers nothing, and a refusal says why", async () => {
        fakeApi();
        open("/account/orders/30");
        await heading("Order 30");
        expect(screen.queryByRole("button", { name: /order$/ })).toBeNull();
    });

    test("a refusal is explained and the dialog stays", async () => {
        fakeApi({ "POST /account/orders/41/cancel": () => [400, { status: 400, detail: "This order can no longer be cancelled." }] });
        const user = open("/account/orders/41");

        await user.click(await screen.findByRole("button", { name: "Cancel order" }));
        await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Cancel order" }));

        expect(await within(screen.getByRole("dialog")).findByRole("alert")).toHaveTextContent("This order can no longer be cancelled.");
    });

    test("somebody else's order is not found", async () => {
        fakeApi();
        open("/account/orders/99");
        await heading("Page not found");
    });

    test.each(["/account/orders", "/account/orders/41"])("%s needs a sign-in and leads back", async address => {
        fakeApi();
        const user = open(address, false);

        await user.type(await screen.findByLabelText("Email"), "ada@example.com");
        await user.type(screen.getByLabelText("Password"), "Passw0rd!");
        await user.click(within(screen.getByRole("main")).getByRole("button", { name: "Sign in" }));

        await heading(address.endsWith("41") ? "Order 41" : "Your orders");
    });

    test("without any the page says so", async () => {
        fakeApi({ "GET /account/orders": () => [200, { items: [], totalCount: 0, page: 1, totalPages: 0 }] });
        open("/account/orders");
        expect(await screen.findByText("You have not ordered anything yet")).toBeVisible();
    });
});

describe("the owner", () => {
    test("sees where every order is", async () => {
        fakeManageApi();
        openAsOwner("/manage/orders");
        expect(await screen.findByRole("row", { name: /Order 12.*Received/ })).toBeVisible();
    });

    test("sends an order and is offered the next step", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/orders/12");

        const status = within(await screen.findByRole("region", { name: "Status" }));
        await user.click(await status.findByRole("button", { name: "Mark as sent" }));

        expect(await status.findByText("On its way")).toBeVisible();
        expect(status.getByRole("button", { name: "Mark as delivered" })).toBeVisible();
        expect(status.queryByRole("button", { name: "Cancel order" })).toBeNull();
        expect(api.sent("POST /api/manage/orders/12/steps")).toEqual([{ step: "Send" }]);
    });

    test("is asked before cancelling, which cannot be undone", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/orders/12");

        const status = within(await screen.findByRole("region", { name: "Status" }));
        await user.click(await status.findByRole("button", { name: "Cancel order" }));
        expect(api.sent("POST /api/manage/orders/12/steps")).toEqual([]);
        await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Cancel order" }));

        await waitFor(() => expect(status.getByText("Cancelled")).toBeVisible());
    });

    test("reads why a customer wants to return an order", async () => {
        const api = fakeManageApi();
        Object.assign(api.stored.orders![0]!, { status: "ReturnRequested", returnReason: "Too <b>large", steps: ["AcceptReturn", "RefuseReturn"] });
        const { user } = openAsOwner("/manage/orders/12");

        const status = within(await screen.findByRole("region", { name: "Status" }));
        expect(await status.findByText(/Too <b>large/)).toBeVisible();
        await user.click(status.getByRole("button", { name: "Refuse return" }));

        expect(await status.findByText("Delivered")).toBeVisible();
    });

    test("a new order has no status yet", async () => {
        fakeManageApi();
        openAsOwner("/manage/orders/new");
        await heading("New order");
        expect(screen.queryByRole("region", { name: "Status" })).toBeNull();
    });
});
