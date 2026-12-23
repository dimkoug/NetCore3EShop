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
const main = () => within(screen.getByRole("main"));
const nothing = { items: [], totalCount: 0, page: 1, pageSize: 12, totalPages: 0 };

describe("blog", () => {
    test("lists the posts with their day and leads to all of a text", async () => {
        fakeApi();
        const user = open("/blog");

        expect(await screen.findByRole("heading", { level: 1, name: "Blog" })).toBeVisible();
        expect(await screen.findByText("20 December 2026")).toBeVisible();
        await user.click(screen.getByRole("link", { name: "Greek coffee in five minutes" }));

        expect(await screen.findByRole("heading", { level: 1, name: "Greek coffee in five minutes" })).toBeVisible();
        expect(screen.getByText(/All of it\./)).toBeVisible();
        expect(main().getByRole("presentation")).toHaveAttribute("src", "/uploaded_files/briki.png");
        expect(main().getByRole("link", { name: "All blog posts" })).toHaveAttribute("href", "/blog");
    });

    test("a category narrows the list and is in the address, without the old page", async () => {
        const api = fakeApi();
        const user = open("/blog?page=2");

        await user.click(await screen.findByRole("link", { name: "Coffee guides" }));

        await waitFor(() => expect(screen.queryByRole("link", { name: "How to choose a laptop" })).toBeNull());
        expect(api.calls()).toContain("GET /api/blog?page=2");
        expect(api.calls().at(-1)).toBe("GET /api/blog?categoryId=2");
        expect(screen.getByRole("link", { name: "Coffee guides" })).toHaveAttribute("aria-current", "page");
        expect(screen.getByRole("link", { name: "All posts" })).not.toHaveAttribute("aria-current");
    });

    test.each(["99", "x"])("an unknown category (%s) has no page", async category => {
        fakeApi();
        open(`/blog?category=${category}`);

        expect(await screen.findByRole("heading", { name: "Page not found" })).toBeVisible();
    });

    test("other pages keep the category", async () => {
        fakeApi({ "GET /blog": () => [200, { ...nothing, items: [{ id: 1, title: "One", excerpt: "-", picture: null, date: "2026-12-20" }], totalCount: 20, totalPages: 2 }] });
        open("/blog?category=2");

        expect(await screen.findByRole("link", { name: "Next" })).toHaveAttribute("href", "/blog?category=2&page=2");
    });
});

describe("events", () => {
    test("show when and where, as the owner typed it, and what is over", async () => {
        fakeApi();
        open("/events");

        const next = within((await screen.findByRole("link", { name: "Coffee tasting" })).closest("li")!);
        expect(next.getByText("5 January 2027, 18:00 to 20:00")).toBeVisible();
        expect(next.getByText("Athens store")).toBeVisible();
        expect(next.queryByText("Over")).toBeNull();
        const past = within(screen.getByRole("link", { name: "Winter fair" }).closest("li")!);
        expect(past.getByText("30 November 2026, 10:00 to 2 December 2026, 18:00")).toBeVisible();
        expect(past.getByText("Over")).toBeVisible();
    });

    test("have a page of their own", async () => {
        fakeApi();
        open("/events/4");

        expect(await screen.findByRole("heading", { level: 1, name: "Coffee tasting" })).toBeVisible();
        expect(screen.getByText("5 January 2027, 18:00 to 20:00")).toBeVisible();
        expect(screen.getByText("Athens store")).toBeVisible();
    });
});

test("press releases have a list and pages", async () => {
    fakeApi();
    const user = open("/press");

    expect(await screen.findByRole("heading", { level: 1, name: "Press releases" })).toBeVisible();
    await user.click(await screen.findByRole("link", { name: "Athens store opens on Sundays" }));

    expect(await screen.findByRole("heading", { level: 1, name: "Athens store opens on Sundays" })).toBeVisible();
    expect(screen.getByText("10 December 2026")).toBeVisible();
});

test("offers say what they are and how long they last", async () => {
    fakeApi();
    open("/offers");

    const offer = within((await screen.findByRole("heading", { name: "Tech weeks" })).closest("li")!);
    expect(offer.getByText("Lower prices on electronics.")).toBeVisible();
    expect(offer.getByText("Until 13 January 2027, 00:00")).toBeVisible();
});

test("the privacy page exists", async () => {
    fakeApi();
    open("/privacy");

    expect(await screen.findByRole("heading", { level: 1, name: "Privacy policy" })).toBeVisible();
});

test.each([
    ["/blog", "GET /blog", nothing], ["/events", "GET /events", nothing], ["/press", "GET /press-releases", nothing], ["/offers", "GET /offers", []],
])("%s says so when there is nothing", async (address, call, reply) => {
    fakeApi({ [call]: () => [200, reply] });
    open(address);

    expect(await screen.findByText(/^There are no .+ at the moment\.$/)).toBeVisible();
    expect(screen.getByRole("heading", { level: 1 })).toBeVisible();
});

test.each(["/blog/99", "/events/99", "/press/99", "/blog/x"])("%s is not found", async address => {
    fakeApi();
    open(address);

    expect(await screen.findByRole("heading", { name: "Page not found" })).toBeVisible();
});

test.each([["/blog", "GET /blog"], ["/events/4", "GET /events/4"], ["/offers", "GET /offers"]])("%s can be tried again", async (address, call) => {
    fakeApi({ [call]: () => [500] });
    open(address);

    expect(await screen.findByRole("button", { name: "Try again" })).toBeVisible();
});

test("HTML in a text is shown as text", async () => {
    const text = "<img src=x onerror=alert(1)> & <b>bold</b>";
    fakeApi({ "GET /blog/3": () => [200, { id: 3, title: text, text, pictures: [], date: "2026-12-20" }] });
    open("/blog/3");

    expect(await screen.findByRole("heading", { level: 1, name: text })).toBeVisible();
    expect(main().getAllByText(text)).toHaveLength(2);
    expect(screen.getByRole("main").querySelector("img, b")).toBeNull();
});

describe("banners", () => {
    const banner = (id: number, parts: object) => ({ id, text: null, url: null, picture: null, ...parts });

    test("stand on the front page above the products", async () => {
        const api = fakeApi({ "GET /banners": () => [200, [
            banner(1, { text: "Free delivery <b>now</b>", url: "/offers" }), banner(2, { text: "Fair", url: "https://example.com/fair", picture: "/uploaded_files/fair.png" }),
            banner(3, { text: "Just so you know" }),
        ]] });
        open("/");

        const inside = await screen.findByRole("link", { name: "Free delivery <b>now</b>" });
        expect(inside).toHaveAttribute("href", "/offers");
        const outside = screen.getByRole("link", { name: "Fair" });
        expect(outside).toHaveAttribute("href", "https://example.com/fair");
        expect(within(outside).getByRole("img", { name: "Fair" })).toHaveAttribute("src", "/uploaded_files/fair.png");
        expect(screen.getByText("Just so you know").closest("a")).toBeNull();
        const products = screen.getByRole("region", { name: "Featured products" });
        expect(inside.compareDocumentPosition(products) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
        expect(api.calls()).toContain("GET /api/banners?location=TOP");
    });

    test("that cannot be loaded do not keep the front page from being shown", async () => {
        fakeApi({ "GET /banners": () => [500] });
        open("/");

        expect(await screen.findByRole("region", { name: "Featured products" })).toBeVisible();
        expect(screen.queryByRole("button", { name: "Try again" })).toBeNull();
    });
});

test("header and footer lead to the content", async () => {
    fakeApi();
    open("/cart");

    const links = (area: HTMLElement) => within(area).getAllByRole("link").map(l => l.getAttribute("href"));
    expect(links(screen.getByRole("navigation", { name: "More from the shop" }))).toEqual(["/offers", "/blog", "/events"]);
    expect(links(screen.getByRole("contentinfo"))).toEqual(expect.arrayContaining(["/offers", "/blog", "/events", "/press", "/privacy"]));
});
