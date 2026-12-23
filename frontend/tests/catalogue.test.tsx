import { act, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, test, vi } from "vitest";
import { fakeManageApi } from "./fakeManageApi";
import { openAsOwner } from "./openManage";

// jsdom cannot drag. The tests do to the page what SortableJS does, and then tell it that the drag has ended.
const lists: { list: HTMLElement; options: any; disabled: boolean }[] = [];
vi.mock("sortablejs", () => ({
    default: class {
        entry;
        constructor(list: HTMLElement, options: any) {
            this.entry = { list, options, disabled: false };
            lists.push(this.entry);
        }
        option(_: string, value: boolean) { this.entry.disabled = value; }
        destroy() { lists.splice(lists.indexOf(this.entry), 1); }
    },
}));
beforeEach(() => { lists.length = 0; });

const listNamed = (name: string) => screen.getByRole("list", { name: `Categories: ${name}` });
/** The titles directly in a list, in the order of the page. */
const titles = (name: string) => [...listNamed(name).children].map(li => li.querySelector("a")!.textContent);

async function drag(title: string, to: string, index: number) {
    const item = screen.getByRole("link", { name: title }).closest("li")!;
    const from = item.parentElement!, target = listNamed(to), oldIndex = [...from.children].indexOf(item);
    // SortableJS gets its lists in an effect, which can run a moment after the links are there.
    const { options } = await waitFor(() => {
        const found = lists.find(l => l.list === from);
        expect(found).toBeDefined();
        return found!;
    });
    options.onStart({ item });
    item.remove();
    target.insertBefore(item, target.children[index] ?? null);
    await act(async () => options.onEnd({ item, from, to: target, oldIndex, newIndex: index }));
}

const move = (id: number) => `POST /api/manage/shop-categories/${id}/move`;

describe("the category tree", () => {
    test("shows all levels, and which categories the public does not see", async () => {
        fakeManageApi();
        openAsOwner("/manage/shop-categories");

        expect(await screen.findByRole("link", { name: "Clothing" })).toHaveAttribute("href", "/manage/shop-categories/1");
        expect(titles("top level")).toEqual(["Clothing", "Home", "Old"]);
        expect(titles("Clothing")).toEqual(["Shoes", "Shirts", "Hats"]);
        expect(within(screen.getByRole("link", { name: "Hats" }).closest("li")!).getByText("Hidden")).toBeVisible();
        expect(within(screen.getByRole("link", { name: "Old" }).closest("li")!).getByText("Deleted")).toBeVisible();
        expect(screen.getByRole("link", { name: "Add a category below Shoes" })).toHaveAttribute("href", "/manage/shop-categories/new?parentId=2");
    });

    test("a category goes up and down with buttons that keep the focus", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/shop-categories");

        await user.click(await screen.findByRole("button", { name: "Move Shoes down" }));
        expect(titles("Clothing")).toEqual(["Shirts", "Shoes", "Hats"]);
        expect(await screen.findByText("Shoes is moved.")).toBeVisible();
        expect(screen.getByRole("button", { name: "Move Shoes down" })).toHaveFocus();
        expect(api.sent(move(2))).toEqual([{ parentId: 1, siblings: [3, 2, 4] }]);

        // At the end only the way back is left.
        await user.keyboard("{Enter}");
        await waitFor(() => expect(api.sent(move(2))).toHaveLength(2));
        expect(titles("Clothing")).toEqual(["Shirts", "Hats", "Shoes"]);
        expect(screen.getByRole("button", { name: "Move Shoes down" })).toBeDisabled();
        await waitFor(() => expect(screen.getByRole("button", { name: "Move Shoes up" })).toHaveFocus());
        expect(screen.getByRole("button", { name: "Move Shirts up" })).toBeDisabled();
    });

    test("dragging moves within a level", async () => {
        const api = fakeManageApi();
        openAsOwner("/manage/shop-categories");
        await screen.findByRole("link", { name: "Hats" });

        await drag("Hats", "Clothing", 0);

        expect(titles("Clothing")).toEqual(["Hats", "Shoes", "Shirts"]);
        expect(api.sent(move(4))).toEqual([{ parentId: 1, siblings: [4, 2, 3] }]);
    });

    test("dragging moves to another parent, to an empty one, and to the top", async () => {
        const api = fakeManageApi();
        openAsOwner("/manage/shop-categories");
        await screen.findByRole("link", { name: "Hats" });

        await drag("Shirts", "Home", 1);
        expect(titles("Home")).toEqual(["Coffee", "Shirts"]);
        expect(titles("Clothing")).toEqual(["Shoes", "Hats"]);
        await screen.findByText("Shirts is moved.");
        await drag("Coffee", "Shirts", 0);
        expect(titles("Shirts")).toEqual(["Coffee"]);
        await screen.findByText("Coffee is moved.");
        await drag("Coffee", "top level", 1);

        expect(titles("top level")).toEqual(["Clothing", "Coffee", "Home", "Old"]);
        expect(api.sent(move(3))).toEqual([{ parentId: 5, siblings: [6, 3] }]);
        expect(api.sent(move(6))).toEqual([{ parentId: 3, siblings: [6] }, { parentId: null, siblings: [1, 6, 5, 7] }]);
    });

    test("dropping it where it was sends nothing", async () => {
        const api = fakeManageApi();
        openAsOwner("/manage/shop-categories");
        await screen.findByRole("link", { name: "Hats" });

        await drag("Shirts", "Clothing", 1);

        expect(titles("Clothing")).toEqual(["Shoes", "Shirts", "Hats"]);
        expect(api.sent(move(3))).toEqual([]);
    });

    test("a refused move goes back, says why and offers to load again", async () => {
        const reason = "The categories were changed in the meantime. Load the page again.";
        const api = fakeManageApi({ overrides: { "POST /shop-categories/2/move": () => [400, { detail: reason }] } });
        const { user } = openAsOwner("/manage/shop-categories");
        await screen.findByRole("link", { name: "Shoes" });

        await drag("Shoes", "Home", 0);
        expect(await screen.findByText(reason)).toBeVisible();
        expect(titles("Clothing")).toEqual(["Shoes", "Shirts", "Hats"]);
        expect(titles("Home")).toEqual(["Coffee"]);

        api.tree[0]!.children.pop();
        await user.click(screen.getByRole("button", { name: "Load again" }));
        await waitFor(() => expect(titles("Clothing")).toEqual(["Shoes", "Shirts"]));
        expect(screen.queryByText(reason)).toBeNull();
    });

    test.each([
        ["up", "Shirts"], ["down", "Shoes"], ["down", "Shirts"],
    ])("a refused move %s of %s gives the focus back to its button", async (way, title) => {
        let refuse = () => {};
        fakeManageApi({ overrides: Object.fromEntries([2, 3].map(id => [`POST /shop-categories/${id}/move`,
            () => new Promise<[number, unknown]>(resolve => { refuse = () => resolve([400, { detail: "Not now." }]); })])) });
        const { user } = openAsOwner("/manage/shop-categories");

        (await screen.findByRole("button", { name: `Move ${title} ${way}` })).focus();
        await user.keyboard("{Enter}");
        expect(titles("Clothing")).not.toEqual(["Shoes", "Shirts", "Hats"]);
        await act(async () => refuse());

        expect(await screen.findByText("Not now.")).toBeVisible();
        expect(titles("Clothing")).toEqual(["Shoes", "Shirts", "Hats"]);
        expect(screen.getByRole("button", { name: `Move ${title} ${way}` })).toHaveFocus();
    });

    test("a refused move leaves the focus where the owner has put it since", async () => {
        let refuse = () => {};
        fakeManageApi({ overrides: {
            "POST /shop-categories/2/move": () => new Promise(resolve => { refuse = () => resolve([400, { detail: "Not now." }]); }),
        } });
        const { user } = openAsOwner("/manage/shop-categories");
        await user.click(await screen.findByRole("button", { name: "Move Shoes down" }));

        screen.getByRole("link", { name: "Add shop category" }).focus();
        await act(async () => refuse());

        await screen.findByText("Not now.");
        expect(screen.getByRole("link", { name: "Add shop category" })).toHaveFocus();
    });

    test("a move after the sign-in has ended goes back and asks for a new one", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/shop-categories");
        await screen.findByRole("link", { name: "Shoes" });
        api.endSession();

        await user.click(screen.getByRole("button", { name: "Move Shoes down" }));

        expect(await screen.findByRole("dialog", { name: "Sign in again" })).toBeVisible();
        expect(titles("Clothing")).toEqual(["Shoes", "Shirts", "Hats"]);
    });

    test("nothing else moves while a move is being saved", async () => {
        let answer = () => {};
        const api = fakeManageApi({ overrides: {
            "POST /shop-categories/2/move": () => new Promise(resolve => { answer = () => resolve([204]); }),
        } });
        const { user } = openAsOwner("/manage/shop-categories");

        await user.click(await screen.findByRole("button", { name: "Move Shoes down" }));
        await user.click(screen.getByRole("button", { name: "Move Shoes down" }));
        await user.click(screen.getByRole("button", { name: "Move Hats up" }));
        expect(lists.every(l => l.disabled)).toBe(true);
        await act(async () => answer());

        expect(titles("Clothing")).toEqual(["Shirts", "Shoes", "Hats"]);
        await waitFor(() => expect(lists.every(l => !l.disabled)).toBe(true));
        expect(api.calls().filter(c => c.endsWith("/move"))).toHaveLength(1);
    });

    test("a category can be deleted", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/shop-categories");

        await user.click(await screen.findByRole("button", { name: "Delete Hats" }));
        await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Delete" }));

        expect(await screen.findByText("“Hats” is deleted.")).toBeVisible();
        expect(api.calls()).toContain("DELETE /api/manage/shop-categories/4");
    });

    test("saving a category sends its features back", async () => {
        const api = fakeManageApi();
        const before = structuredClone(api.stored["shop-categories"]![1]);
        const { user } = openAsOwner("/manage/shop-categories/2");

        await user.click(await screen.findByRole("button", { name: "Save" }));

        await screen.findByText("“Shoes” is saved.");
        expect(before!.features).toHaveLength(1);
        expect(api.sent("PUT /api/manage/shop-categories/2")).toEqual([before]);
    });

    test("a new one below another has its parent chosen", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/shop-categories");

        await user.click(await screen.findByRole("link", { name: "Add a category below Home" }));
        await user.type(await screen.findByLabelText("Title"), "Lamps");
        await screen.findByRole("option", { name: "Clothing" });
        expect(screen.getByLabelText("Parent")).toHaveValue("5");
        await user.click(screen.getByRole("button", { name: "Save" }));

        await screen.findByText("“Lamps” is saved.");
        expect(api.sent("POST /api/manage/shop-categories")[0]).toMatchObject({ title: "Lamps", parentId: 5, order: 0 });
    });
});

describe("products", () => {
    test("are found by title, and the search is part of the address", async () => {
        const api = fakeManageApi();
        const { user, address } = openAsOwner("/manage/products?page=3");

        await user.type(await screen.findByRole("searchbox", { name: "Search products" }), "tee & co{Enter}");

        await waitFor(() => expect(api.calls()).toContain("GET /api/manage/products?q=tee+%26+co"));
        expect(address()).toBe("/manage/products?q=tee+%26+co");
        expect(await screen.findByText("Nothing found")).toBeVisible();
        await user.clear(screen.getByRole("searchbox", { name: "Search products" }));
        await user.type(screen.getByRole("searchbox", { name: "Search products" }), "product 1{Enter}");
        expect(await screen.findByRole("row", { name: /Product 1 .*€1,299.50/ })).toBeVisible();
    });

    test("go only in the lowest categories, but one that is chosen already can be let go", async () => {
        const api = fakeManageApi();
        api.stored.products![0]!.selectedCategories = [1, 2];
        const { user } = openAsOwner("/manage/products/1");

        const categories = within(await screen.findByRole("group", { name: "Categories" }));
        await user.click(await categories.findByRole("checkbox", { name: "Clothing" }));
        expect(categories.getByRole("checkbox", { name: "Coffee" })).not.toBeChecked();
        expect(categories.queryByRole("checkbox", { name: "Home" })).toBeNull();
        await user.click(screen.getByRole("button", { name: "Save" }));

        await screen.findByText(/is saved/);
        expect(api.sent("PUT /api/manage/products/1")[0]).toMatchObject({ selectedCategories: [2] });
    });

    test("keep their pictures and all else when nothing is changed", async () => {
        const api = fakeManageApi();
        const before = structuredClone(api.stored.products![0]);
        const { user } = openAsOwner("/manage/products/1");

        await user.click(await screen.findByRole("button", { name: "Save" }));

        await screen.findByText(/is saved/);
        expect(before!.children).toHaveLength(1);
        expect(api.sent("PUT /api/manage/products/1")).toEqual([before]);
    });

    test("say so when their pictures and features cannot be loaded, and try again", async () => {
        let asked = 0;
        const api = fakeManageApi({ overrides: { "GET /products/1": () => asked++ === 1 ? [500] : [200, api.stored.products![0]] } });
        const { user } = openAsOwner("/manage/products/1");

        // The form has loaded, and what is below it has not.
        await user.type(await screen.findByLabelText("Title"), " new");
        await user.click(await screen.findByRole("button", { name: "Try again" }));

        expect(await screen.findByRole("region", { name: "Features" })).toBeVisible();
        expect(screen.getByLabelText("Title")).toHaveValue("Product 1 new");
    });

    test("cannot go well with themselves", async () => {
        fakeManageApi();
        const { user } = openAsOwner("/manage/products/2");

        await user.type(await screen.findByRole("searchbox", { name: "Goes well with" }), "product 2");

        expect(await screen.findByRole("button", { name: "Product 20" })).toBeVisible();
        expect(screen.queryByRole("button", { name: "Product 2" })).toBeNull();
    });

    test("a stored picture can be deleted without losing what was typed", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/products/1");
        await user.type(await screen.findByLabelText("Title"), " new");

        await user.click(await screen.findByRole("button", { name: "Delete picture 1" }));
        api.stored.products![0]!.media = [];
        await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Delete" }));

        await waitFor(() => expect(screen.queryByRole("button", { name: "Delete picture 1" })).toBeNull());
        expect(api.calls()).toContain("DELETE /api/manage/media/1");
        expect(screen.getByLabelText("Title")).toHaveValue("Product 1 new");
    });

    test("get a feature by choosing it and then one of its values, and lose it again", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/products/1");
        const features = within(await screen.findByRole("region", { name: "Features" }));
        await user.type(screen.getByLabelText("Title"), " new");

        expect(features.queryByLabelText("Value")).toBeNull();
        await user.selectOptions(await features.findByLabelText("Feature"), await features.findByRole("option", { name: "Colour" }));
        await user.selectOptions(await features.findByLabelText("Value"), await features.findByRole("option", { name: "Red" }));
        await user.click(features.getByRole("button", { name: "Add" }));

        await user.click(await features.findByRole("button", { name: "Remove Colour: Red" }));
        await waitFor(() => expect(features.queryByRole("button", { name: "Remove Colour: Red" })).toBeNull());
        expect(api.sent("POST /api/manage/products/1/attributes")).toEqual([{ featureAttributeId: 2 }]);
        expect(api.calls()).toContain("DELETE /api/manage/products/1/attributes/2");
        expect(screen.getByLabelText("Title")).toHaveValue("Product 1 new");
    });

    test("a refused feature says why", async () => {
        fakeManageApi({ overrides: { "POST /products/1/attributes": () => [400, { detail: "The product has this already." }] } });
        const { user } = openAsOwner("/manage/products/1");
        const features = within(await screen.findByRole("region", { name: "Features" }));

        await user.selectOptions(await features.findByLabelText("Feature"), await features.findByRole("option", { name: "Colour" }));
        await user.selectOptions(await features.findByLabelText("Value"), await features.findByRole("option", { name: "Black" }));
        await user.click(features.getByRole("button", { name: "Add" }));

        expect(await features.findByRole("alert")).toHaveTextContent("The product has this already.");
    });
});

describe("features and their values", () => {
    test("open as lists and forms", async () => {
        const api = fakeManageApi();
        const { user, router } = openAsOwner("/manage/features/1");

        expect(await within(await screen.findByRole("group", { name: "Categories" })).findByRole("checkbox", { name: "Shoes" })).toBeChecked();
        await user.click(screen.getByRole("button", { name: "Save" }));
        await screen.findByText("“Colour” is saved.");

        await router.navigate("/manage/feature-attributes");
        expect(await screen.findByRole("row", { name: /Red Colour/ })).toBeVisible();
        await user.click(screen.getByRole("link", { name: "Red" }));
        await screen.findByRole("option", { name: "Colour" });
        expect(screen.getByLabelText("Feature")).toHaveValue("1");
        await user.click(screen.getByRole("button", { name: "Save" }));
        await screen.findByText("“Red” is saved.");
        expect(api.sent("PUT /api/manage/feature-attributes/2")[0]).toMatchObject({ featureId: 1 });
    });
});
