import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router";
import { describe, expect, test } from "vitest";
import { App } from "../src/App";
import { fakeApi } from "./fakeApi";
import { fakeManageApi } from "./fakeManageApi";
import { openAsOwner } from "./openManage";

const phone = {
    id: 1, title: "Aurora One", brand: "Aurora", price: 699, offerPrice: null, picture: "/a.svg", description: null, pictures: ["/a.svg"], features: [],
    related: [], categoryId: 2, deliveryOptions: [], soldOut: false, left: null, rating: { average: 3.5, count: 2 },
};
const reviews = [
    { id: 2, name: "Bob <b>", stars: 2, text: null, writtenAt: "2026-12-22T09:00:00Z" },
    { id: 1, name: "Ada", stars: 5, text: "Very good.\nStill works.", writtenAt: "2026-12-20T09:00:00Z" },
];
const list = (items: object[]) => () => [200, { items, totalCount: items.length, page: 1, totalPages: 1 }] as [number, unknown];

function open(signedIn = true) {
    if (signedIn) sessionStorage.setItem("session", JSON.stringify({ email: "ada@example.com", accessToken: "token-1", refreshToken: "refresh-1", expiresAt: Date.now() + 3_600_000, roles: [] }));
    render(<MemoryRouter initialEntries={["/product/1"]}><App /></MemoryRouter>);
    return userEvent.setup();
}
const section = async () => within(await screen.findByRole("region", { name: "Reviews" }));

describe("the page of a product", () => {
    test("shows the average and the reviews", async () => {
        fakeApi({ "GET /products/1": () => [200, phone], "GET /products/1/reviews": list(reviews) });
        open(false);

        expect(await screen.findByRole("link", { name: "3.5 of 5 stars, 2 reviews" })).toHaveAttribute("href", "#reviews");
        const items = await (await section()).findAllByRole("listitem");
        expect(items[0]).toHaveTextContent("Bob <b> 22 December 2026");
        expect(within(items[0]!).getByRole("img", { name: "2 of 5 stars" })).toBeVisible();
        expect(items[1]).toHaveTextContent("Very good. Still works.");
        expect((await section()).queryByRole("button")).toBeNull();
    });

    test("says that there are none yet, without an average", async () => {
        fakeApi();
        open(false);

        expect(await (await section()).findByText("There are no reviews yet.")).toBeVisible();
        expect(screen.queryByRole("link", { name: /of 5 stars/ })).toBeNull();
    });

    test("keeps working when the reviews cannot be loaded", async () => {
        let works = false;
        fakeApi({ "GET /products/1/reviews": () => works ? list(reviews)() : [500] });
        const user = open(false);

        expect(await screen.findByRole("heading", { level: 1, name: "Aurora One" })).toBeVisible();
        works = true;
        await user.click(await (await section()).findByRole("button", { name: "Try again" }));
        expect(await (await section()).findAllByRole("listitem")).toHaveLength(2);
    });
});

describe("a customer", () => {
    test("who has not received the product cannot review it", async () => {
        const api = fakeApi();
        open();

        await (await section()).findByText("There are no reviews yet.");
        await waitFor(() => expect(api.calls()).toContain("GET /api/account/reviews/1"));
        expect((await section()).queryByRole("button")).toBeNull();
    });

    test("writes a review, sees that it waits, changes it and deletes it", async () => {
        let mine: object | null = null;
        const api = fakeApi({
            "GET /account/reviews/1": () => [200, { canReview: true, review: mine }],
            "PUT /account/reviews/1": () => {
                mine = { id: 9, status: "Waiting", ...api.requests.findLast(r => r.call === "PUT /api/account/reviews/1")!.body };
                return [204];
            },
            "DELETE /account/reviews/1": () => { mine = null; return [204]; },
        });
        const user = open();

        await user.click(await (await section()).findByRole("button", { name: "Write a review" }));
        await user.selectOptions(screen.getByLabelText("Stars"), "4 stars");
        await user.type(screen.getByLabelText("Name"), "Ada");
        await user.type(screen.getByLabelText("Your review"), "Good");
        await user.click(screen.getByRole("button", { name: "Send review" }));

        expect(await (await section()).findByText("Your review appears here when we have approved it.")).toBeVisible();
        expect(api.requests.find(r => r.call === "PUT /api/account/reviews/1")!.body).toEqual({ stars: 4, name: "Ada", text: "Good" });

        await user.click((await section()).getByRole("button", { name: "Change your review" }));
        expect(screen.getByLabelText("Your review")).toHaveValue("Good");
        await user.selectOptions(screen.getByLabelText("Stars"), "1 star");
        await user.click(screen.getByRole("button", { name: "Send review" }));
        await waitFor(async () => expect((await section()).getByRole("img", { name: "1 of 5 stars" })).toBeVisible());

        await user.click((await section()).getByRole("button", { name: "Delete your review" }));
        expect(await (await section()).findByRole("button", { name: "Write a review" })).toBeVisible();
    });

    test("learns that it was refused, and why sending failed", async () => {
        fakeApi({
            "GET /account/reviews/1": () => [200, { canReview: true, review: { id: 9, status: "Refused", stars: 1, name: "Ada", text: "Rude" } }],
            "PUT /account/reviews/1": () => [400, { status: 400, detail: "Try another time." }],
        });
        const user = open();

        expect(await (await section()).findByText("We did not approve your review. You can change it.")).toBeVisible();
        await user.click((await section()).getByRole("button", { name: "Change your review" }));
        await user.click(screen.getByRole("button", { name: "Send review" }));
        expect(await screen.findByRole("alert")).toHaveTextContent("Try another time.");
        expect(screen.getByLabelText("Your review")).toHaveValue("Rude");
    });
});

describe("the owner", () => {
    test("sees what waits and approves it", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/reviews");

        const row = await screen.findByRole("row", { name: /Aurora One.*Eleni <b>.*Waiting/ });
        expect(screen.queryByRole("button", { name: /^Delete/ })).toBeNull();
        await user.click(within(row).getByRole("link", { name: "Aurora One" }));

        expect(await screen.findByText("It broke <i>")).toBeVisible();
        expect(screen.getByRole("img", { name: "1 of 5 stars" })).toBeVisible();
        await user.selectOptions(screen.getByLabelText("Decision"), "Approved");
        await user.click(screen.getByRole("button", { name: "Save" }));

        await screen.findByRole("row", { name: /Aurora One.*Approved/ });
        // With what the owner saw, so that a change in between is noticed.
        expect(api.sent("PUT /api/manage/reviews/1")).toMatchObject([{ status: "Approved", stars: 1, name: "Eleni <b>", text: "It broke <i>" }]);
    });
});
