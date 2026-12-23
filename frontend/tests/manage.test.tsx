import { act, cleanup, fireEvent, screen, waitFor, within } from "@testing-library/react";
import type { UserEvent as User } from "@testing-library/user-event";
import { describe, expect, test, vi } from "vitest";
import { fakeManageApi, rememberOwner } from "./fakeManageApi";
import { open, openAsOwner } from "./openManage";

const heading = (name: string) => screen.findByRole("heading", { level: 1, name });
const save = { name: "Save" };

async function enterPassword(user: User) {
    await user.type(await screen.findByLabelText("Email"), "owner@example.com");
    await user.type(screen.getByLabelText("Password"), "Passw0rd!");
    await user.click(screen.getByRole("button", { name: "Sign in" }));
}
async function rename(user: User, title: string) {
    const field = await screen.findByLabelText("Title");
    await user.clear(field);
    await user.type(field, title);
}

describe("who gets in", () => {
    test("a visitor signs in first and then gets to the page they wanted", async () => {
        fakeManageApi();
        const { user, address } = open("/manage/brands?page=2");

        await enterPassword(user);

        expect(await screen.findByRole("link", { name: "Brand 51" })).toBeVisible();
        expect(address()).toBe("/manage/brands?page=2");
    });

    test("a customer is told that this is for the owner, and nothing is asked for", async () => {
        const api = fakeManageApi({ roles: ["Client"] });
        rememberOwner(["Client"]);
        open("/manage/brands");

        expect(await heading("Only for the owner of the shop")).toBeVisible();
        expect(api.calls()).toEqual([]);
    });

    test("only an owner sees the way to the management area", async () => {
        fakeManageApi();
        const { user } = open("/");
        expect(screen.queryByRole("link", { name: "Manage shop" })).toBeNull();

        await user.click(screen.getByRole("link", { name: "Sign in" }));
        await enterPassword(user);
        await user.click(await screen.findByRole("link", { name: "Manage shop" }));

        expect(await heading("Manage shop")).toBeVisible();
    });

    test("an owner with two-step sign-in is asked for the code", async () => {
        const api = fakeManageApi({ twoStep: true });
        const { user } = open("/manage");

        await enterPassword(user);
        const code = await screen.findByLabelText("Code from your authenticator app");
        expect(code).toHaveFocus();
        expect(screen.queryByRole("alert")).toBeNull();
        await user.type(code, "000000{Enter}");
        expect(await screen.findByRole("alert")).toHaveTextContent("This code is not right.");
        await user.clear(code);
        await user.type(code, "123456{Enter}");

        expect(await heading("Manage shop")).toBeVisible();
        expect(api.sent("POST /api/auth/login").at(-1)).toMatchObject({ password: "Passw0rd!", code: "123456" });
    });

    test("a recovery code works instead of the phone", async () => {
        const api = fakeManageApi({ twoStep: true });
        const { user } = open("/manage");

        await enterPassword(user);
        await user.click(await screen.findByRole("button", { name: "Use a recovery code" }));
        await user.type(screen.getByLabelText("Recovery code"), "AAAA-BBBB{Enter}");

        expect(await heading("Manage shop")).toBeVisible();
        expect(api.sent("POST /api/auth/login").at(-1)).toMatchObject({ recoveryCode: "AAAA-BBBB" });
    });

    test.each([false, true])("signing out also works after the sign-in has ended (with a changed form: %s)", async changed => {
        const api = fakeManageApi();
        const { user, address } = openAsOwner("/manage/tags/1");
        await rename(user, "Mine");
        api.endSession();
        await user.click(screen.getByRole("button", save));
        await user.click(within(await screen.findByRole("dialog", { name: "Sign in again" })).getByRole("button", { name: "Close" }));
        if (!changed) await rename(user, "Tag 1");

        await user.click(screen.getByRole("button", { name: "Sign out" }));
        if (changed) await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Leave without saving" }));

        await waitFor(() => expect(address()).toBe("/"));
        expect(screen.queryByRole("dialog")).toBeNull();
    });

    test.each([
        ["a list", "/manage/tags", "Tag 1"], ["a form", "/manage/tags/1", "Title"], ["the category tree", "/manage/shop-categories", "Clothing"],
        ["the ready-made offers", "/manage/offers/templates", "Use Flash sale"],
    ])("%s that could not load offers to sign in when the dialog was closed", async (_, path, content) => {
        const api = fakeManageApi();
        api.endSession();
        const { user } = openAsOwner(path);
        await user.click(within(await screen.findByRole("dialog", { name: "Sign in again" })).getByRole("button", { name: "Close" }));

        await user.click(await screen.findByRole("button", { name: "Sign in" }));
        await user.type(within(await screen.findByRole("dialog", { name: "Sign in again" })).getByLabelText("Password"), "Passw0rd!{Enter}");

        expect(await screen.findByRole(content === "Title" ? "textbox" : "link", { name: content })).toBeVisible();
        expect(screen.queryByRole("button", { name: "Sign in" })).toBeNull();
    });

    test("signing out leads back to the shop", async () => {
        fakeManageApi();
        const { user, address } = openAsOwner("/manage/tags");

        await user.click(await screen.findByRole("button", { name: "Sign out" }));

        await waitFor(() => expect(address()).toBe("/"));
        expect(sessionStorage.getItem("session")).toBeNull();
    });
});

describe("lists", () => {
    test("the menu leads to every section and marks the current one", async () => {
        fakeManageApi();
        const { user } = openAsOwner("/manage");

        const menu = within(await screen.findByRole("navigation", { name: "Manage shop" }));
        await user.click(menu.getByRole("link", { name: "Tags" }));

        expect(await screen.findByRole("link", { name: "Tag 3" })).toBeVisible();
        expect(menu.getByRole("link", { name: "Tags" })).toHaveAttribute("aria-current", "page");
    });

    test("have pages, which are part of the address", async () => {
        const api = fakeManageApi();
        const { user, address } = openAsOwner("/manage/brands");

        await user.click(await screen.findByRole("link", { name: "Next" }));

        expect(await screen.findByRole("link", { name: "Brand 51" })).toBeVisible();
        expect(screen.queryByRole("link", { name: "Brand 1" })).toBeNull();
        expect(address()).toBe("/manage/brands?page=2");
        expect(api.calls()).toContain("GET /api/manage/brands?page=2");
    });

    test("show what the public does not see", async () => {
        const api = fakeManageApi();
        Object.assign(api.stored.tags![0]!, { published: false });
        Object.assign(api.stored.tags![1]!, { deleted: true });
        openAsOwner("/manage/tags");

        expect(within(await screen.findByRole("row", { name: /Tag 1/ })).getByText("Hidden")).toBeVisible();
        expect(within(screen.getByRole("row", { name: /Tag 2/ })).getByText("Deleted")).toBeVisible();
        expect(within(screen.getByRole("row", { name: /Tag 3/ })).getByText("Published")).toBeVisible();
    });

    test("an empty one offers to add something", async () => {
        const api = fakeManageApi();
        api.stored.tags!.length = 0;
        openAsOwner("/manage/tags");

        expect(await screen.findByText("No tags yet")).toBeVisible();
        expect(screen.getAllByRole("link", { name: "Add tag" })[0]).toHaveAttribute("href", "/manage/tags/new");
    });

    test("one that cannot be loaded can be tried again", async () => {
        let fail = true;
        fakeManageApi({ overrides: { "GET /tags": () => fail ? [500] : [200, { items: [], totalCount: 0, page: 1, totalPages: 0 }] } });
        const { user } = openAsOwner("/manage/tags");

        await screen.findByRole("alert");
        fail = false;
        await user.click(screen.getByRole("button", { name: "Try again" }));

        expect(await screen.findByText("No tags yet")).toBeVisible();
    });

    test("deleting asks first, in the page", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/tags");

        await user.click(await screen.findByRole("button", { name: "Delete Tag 2" }));
        const dialog = within(screen.getByRole("dialog"));
        await user.click(dialog.getByRole("button", { name: "Cancel" }));
        expect(screen.queryByRole("dialog")).toBeNull();
        expect(api.stored.tags).toHaveLength(3);

        await user.click(screen.getByRole("button", { name: "Delete Tag 2" }));
        await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Delete" }));

        // First, because the open dialog hides the links behind it as well.
        expect(await screen.findByText("“Tag 2” is deleted.")).toBeVisible();
        await waitFor(() => expect(screen.queryByRole("link", { name: "Tag 2" })).toBeNull());
        expect(screen.getByRole("link", { name: "Tag 3" })).toBeVisible();
    });

    test("a refused deletion says why and leaves the item", async () => {
        fakeManageApi({ overrides: { "DELETE /brands/1": () => [400, { detail: "This brand still has products." }] } });
        const { user } = openAsOwner("/manage/brands");

        await user.click(await screen.findByRole("button", { name: "Delete Brand 1" }));
        const dialog = within(screen.getByRole("dialog"));
        await user.click(dialog.getByRole("button", { name: "Delete" }));

        expect(await dialog.findByRole("alert")).toHaveTextContent("This brand still has products.");
        expect(screen.getByRole("link", { name: "Brand 1" })).toBeInTheDocument();
    });

    test("an unknown section or item is not found", async () => {
        fakeManageApi();
        const { router } = openAsOwner("/manage/nothing");
        expect(await heading("Page not found")).toBeVisible();

        await router.navigate("/manage/tags/99");
        expect(await screen.findByText(/no longer exists/)).toBeVisible();
    });
});

describe("forms", () => {
    test("add something and go back to the list", async () => {
        const api = fakeManageApi();
        const { user, address } = openAsOwner("/manage/tags");

        await user.click(await screen.findByRole("link", { name: "Add tag" }));
        expect(await heading("New tag")).toBeVisible();
        await user.type(screen.getByLabelText("Title"), "Sale <b>");
        await user.click(screen.getByRole("checkbox", { name: "Published" }));
        await user.click(screen.getByRole("button", save));

        expect(await screen.findByText("“Sale <b>” is saved.")).toBeVisible();
        expect(address()).toBe("/manage/tags");
        expect(api.sent("POST /api/manage/tags")).toEqual([{ title: "Sale <b>", published: true, deleted: false }]);
    });

    test("say only once that something is saved", async () => {
        fakeManageApi();
        const { user, router } = openAsOwner("/manage/tags/1");
        await user.click(await screen.findByRole("button", save));
        await screen.findByText("“Tag 1” is saved.");
        const saved = router.state.location;

        await user.click(screen.getByRole("link", { name: "Brands" }));
        await screen.findByRole("link", { name: "Brand 1" });
        await act(() => router.navigate(-1));
        await screen.findByRole("link", { name: "Tag 1" });
        expect(screen.queryByText("“Tag 1” is saved.")).toBeNull();

        // The browser also keeps it when the page is loaded again.
        cleanup();
        openAsOwner(saved);
        await screen.findByRole("link", { name: "Tag 1" });
        expect(screen.queryByText("“Tag 1” is saved.")).toBeNull();
    });

    test("keep the keyboard in the page after saving", async () => {
        fakeManageApi();
        const { user } = openAsOwner("/manage/tags/1");

        (await screen.findByRole("button", { name: "Save and keep editing" })).focus();
        await user.keyboard("{Enter}");

        expect(await screen.findByText("“Tag 1” is saved.")).toHaveFocus();
        await screen.findByLabelText("Title");
        expect(screen.getByText("“Tag 1” is saved.")).toHaveFocus();
    });

    test("change something and keep what the form does not show", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/banners/1");

        await user.type(await screen.findByLabelText(/^Link/), "?q=tee");
        await user.click(screen.getByRole("button", save));

        await screen.findByText(/is saved/);
        expect(api.sent("PUT /api/manage/banners/1")).toEqual([{
            id: 1, location: "TOP", url: "/products?q=tee", order: 7, code: null, imagePath: "banner.png", published: true, deleted: false,
        }]);
    });

    test("send an unchanged item back as it was", async () => {
        const api = fakeManageApi();
        const before = structuredClone(api.stored);
        const { user, router } = openAsOwner("/manage");

        for (const section of ["appointments", "media", "press-releases", "blog-categories", "blog-posts", "events"]) {
            await router.navigate(`/manage/${section}/1`);
            await user.click(await screen.findByRole("button", save));
            await waitFor(() => expect(router.state.location.pathname).toBe(`/manage/${section}`));
            // The address changes first. Until this form is gone, the next round could click its button again.
            await waitFor(() => expect(screen.queryByRole("button", save)).toBeNull());
            expect(api.sent(`PUT /api/manage/${section}/1`), section).toEqual([before[section]![0]]);
        }
    });

    test("save and stay, or go on with the next new one", async () => {
        const api = fakeManageApi();
        const { user, address } = openAsOwner("/manage/tags/new");

        await user.type(await screen.findByLabelText("Title"), "First");
        await user.click(screen.getByRole("button", { name: "Save and add another" }));
        await waitFor(() => expect(screen.getByLabelText("Title")).toHaveValue(""));
        expect(address()).toBe("/manage/tags/new");

        await user.type(screen.getByLabelText("Title"), "Second");
        await user.click(screen.getByRole("button", { name: "Save and keep editing" }));
        await waitFor(() => expect(address()).toBe("/manage/tags/5"));
        expect(await screen.findByLabelText("Title")).toHaveValue("Second");
        expect(api.stored.tags!.map(t => t.title).slice(3)).toEqual(["First", "Second"]);
    });

    test("a refused save keeps what was typed and says why, beside the field where it can", async () => {
        fakeManageApi({ overrides: {
            "PUT /tags/1": () => [400, { errors: { Title: ["This title is taken."], "": ["Something else is wrong."] } }],
        } });
        const { user } = openAsOwner("/manage/tags/1");

        await rename(user, "Mine");
        await user.click(screen.getByRole("button", save));

        expect(await screen.findByRole("alert")).toHaveTextContent("Something else is wrong.");
        expect(screen.getByLabelText("Title")).toHaveValue("Mine");
        expect(screen.getByLabelText("Title")).toHaveAccessibleDescription("This title is taken.");
    });

    test("a sign-in that ended while typing costs nothing", async () => {
        const api = fakeManageApi();
        const { user, address } = openAsOwner("/manage/tags/1");
        await rename(user, "Long text");
        api.endSession();

        await user.click(screen.getByRole("button", save));
        const dialog = within(await screen.findByRole("dialog", { name: "Sign in again" }));
        expect(dialog.getByText("owner@example.com")).toBeVisible();
        await user.type(dialog.getByLabelText("Password"), "Passw0rd!");
        await user.click(dialog.getByRole("button", { name: "Sign in" }));

        await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
        expect(address()).toBe("/manage/tags/1");
        expect(screen.getByLabelText("Title")).toHaveValue("Long text");
        await user.click(screen.getByRole("button", save));
        await screen.findByText("“Long text” is saved.");
        expect(api.stored.tags![0]!.title).toBe("Long text");
    });

    test("a list loads after signing in again", async () => {
        const api = fakeManageApi();
        api.endSession();
        const { user } = openAsOwner("/manage/tags");

        await user.type(within(await screen.findByRole("dialog")).getByLabelText("Password"), "Passw0rd!{Enter}");

        expect(await screen.findByRole("link", { name: "Tag 1" })).toBeVisible();
    });

    test("a double click saves once", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/tags/new");

        await user.type(await screen.findByLabelText("Title"), "Once");
        const button = screen.getByRole("button", save);
        await user.dblClick(button);
        // Until the list appears, the form is still there although it is saved.
        while (button.isConnected) await user.click(button);

        await screen.findByText("“Once” is saved.");
        expect(api.sent("POST /api/manage/tags")).toHaveLength(1);
    });

    test("leaving a changed form asks first", async () => {
        const api = fakeManageApi();
        const { user, address } = openAsOwner("/manage/tags/1");
        await rename(user, "Changed");
        const menu = within(screen.getByRole("navigation", { name: "Manage shop" }));

        await user.click(menu.getByRole("link", { name: "Brands" }));
        await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Keep editing" }));
        expect(address()).toBe("/manage/tags/1");
        expect(screen.getByLabelText("Title")).toHaveValue("Changed");

        await user.click(screen.getByRole("button", { name: "Sign out" }));
        await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Keep editing" }));
        expect(sessionStorage.getItem("session")).not.toBeNull();

        await user.click(menu.getByRole("link", { name: "Brands" }));
        await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Leave without saving" }));
        expect(await screen.findByRole("link", { name: "Brand 1" })).toBeVisible();
        expect(api.stored.tags![0]!.title).toBe("Tag 1");
    });

    test("closing the tab with a changed form makes the browser ask", async () => {
        fakeManageApi();
        const { user } = openAsOwner("/manage/tags/1");
        await screen.findByLabelText("Title");
        const close = () => !window.dispatchEvent(new Event("beforeunload", { cancelable: true }));

        expect(close()).toBe(false);
        await rename(user, "Changed");
        expect(close()).toBe(true);
        await rename(user, "Tag 1");
        expect(close()).toBe(false);
    });

    test("an unchanged form can be left at once", async () => {
        fakeManageApi();
        const { user } = openAsOwner("/manage/tags/1");
        await screen.findByLabelText("Title");

        await user.click(screen.getByRole("link", { name: "Brands" }));

        expect(await screen.findByRole("link", { name: "Brand 1" })).toBeVisible();
    });

    test("an item can be deleted from its form, also after a change", async () => {
        const api = fakeManageApi();
        const { user, address } = openAsOwner("/manage/tags/1");
        await rename(user, "Changed");

        await user.click(screen.getByRole("button", { name: "Delete" }));
        await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Delete" }));

        await waitFor(() => expect(address()).toBe("/manage/tags"));
        expect(api.stored.tags).toHaveLength(2);
    });

    test("one can be filled in by the address", async () => {
        fakeManageApi();
        openAsOwner("/manage/events/new?title=Fair&eventLocationId=2&selectedTags=1&selectedTags=3&published=true&order=9");

        expect(await screen.findByLabelText("Title")).toHaveValue("Fair");
        await waitFor(() => expect(screen.getByLabelText("Location")).toHaveValue("2"));
        expect(await screen.findByRole("checkbox", { name: "Tag 1" })).toBeChecked();
        expect(screen.getByRole("checkbox", { name: "Tag 2" })).not.toBeChecked();
        expect(screen.getByRole("checkbox", { name: "Tag 3" })).toBeChecked();
        expect(screen.getByRole("checkbox", { name: "Published" })).toBeChecked();
    });

    test("something new needs its details, and they are sent as the API expects them", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/events/new");

        await user.type(await screen.findByLabelText("Title"), "Fair");
        await user.click(screen.getByRole("button", save));
        expect(api.sent("POST /api/manage/events")).toEqual([]);

        await user.selectOptions(screen.getByLabelText("Location"), await screen.findByRole("option", { name: "Hall 2" }));
        await user.type(screen.getByLabelText("Description"), "Come!");
        fireEvent.change(screen.getByLabelText("Starts at"), { target: { value: "2027-01-02T10:00" } });
        fireEvent.change(screen.getByLabelText("Ends at"), { target: { value: "2027-01-02T12:00" } });
        await user.click(screen.getByRole("checkbox", { name: "Tag 2" }));
        await user.click(screen.getByRole("button", save));

        await screen.findByText("“Fair” is saved.");
        expect(api.sent("POST /api/manage/events")).toEqual([{
            title: "Fair", eventLocationId: 2, description: "Come!", startDate: "2027-01-02T10:00:00", endDate: "2027-01-02T12:00:00",
            selectedTags: [2], newMedia: [], published: false, deleted: false,
        }]);
    });

    test("a category cannot be chosen as its own parent", async () => {
        fakeManageApi();
        openAsOwner("/manage/blog-categories/2");

        expect(await screen.findByRole("option", { name: "Topic 1" })).toBeInTheDocument();
        expect(screen.queryByRole("option", { name: "Topic 2" })).toBeNull();
    });
});

describe("pictures", () => {
    const picture = (name = "tee.png", size = 5) => new File([new Uint8Array(size)], name, { type: "image/png" });

    test("are uploaded, shown and saved by name", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/press-releases/1");

        await user.upload(await screen.findByLabelText(/^Picture/), picture());
        expect(await screen.findByRole("img", { name: "Chosen picture" })).toHaveAttribute("src", "/uploaded_files/stored.png");
        await user.click(screen.getByRole("button", save));

        await screen.findByText(/is saved/);
        const upload = api.sent("POST /api/manage/uploads")[0] as FormData;
        expect((upload.get("file") as File).name).toBe("tee.png");
        expect(api.sent("PUT /api/manage/press-releases/1")[0]).toMatchObject({ mediaPath: "stored.png" });
    });

    test("can be taken away", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/banners/1");

        await user.click(await screen.findByRole("button", { name: "Remove picture" }));
        await user.click(screen.getByRole("button", save));

        await screen.findByText(/is saved/);
        expect(api.stored.banners![0]!.imagePath).toBeNull();
    });

    test("one that was never saved can be taken away too", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/press-releases/1");

        await user.upload(await screen.findByLabelText(/^Picture/), picture());
        await user.click(await screen.findByRole("button", { name: "Remove picture" }));
        await user.click(screen.getByRole("button", save));

        await screen.findByText(/is saved/);
        // The API refuses an empty text where there is nothing to take away.
        expect(api.sent("PUT /api/manage/press-releases/1")[0]).toMatchObject({ mediaPath: null });
    });

    test("several can be added at once", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/blog-posts/1");

        await user.upload(await screen.findByLabelText(/^Pictures/), [picture("a.png"), picture("b.png")]);
        await waitFor(() => expect(screen.getAllByRole("img", { name: /Chosen picture/ })).toHaveLength(2));
        await user.click(screen.getAllByRole("button", { name: /Remove picture/ })[0]!);
        await user.click(screen.getByRole("button", save));

        await screen.findByText(/is saved/);
        expect(api.sent("PUT /api/manage/blog-posts/1")[0]).toMatchObject({ newMedia: ["stored.png"] });
    });

    test("one that is too large is not even sent", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/banners/1");

        await user.upload(await screen.findByLabelText(/^Picture/), picture("big.png", 10 * 1024 * 1024 + 1));

        expect(await screen.findByText("big.png is larger than 10 MB.")).toBeVisible();
        expect(api.sent("POST /api/manage/uploads")).toEqual([]);
    });

    test("a refused one says why, also when nginx refuses it", async () => {
        let reply: [number, unknown?] = [400, { detail: "Choose a JPG, PNG, GIF, WebP or AVIF picture." }];
        fakeManageApi({ overrides: { "POST /uploads": () => reply } });
        const { user } = openAsOwner("/manage/banners/1");
        const field = await screen.findByLabelText(/^Picture/);

        await user.upload(field, picture());
        expect(await screen.findByText("Choose a JPG, PNG, GIF, WebP or AVIF picture.")).toBeVisible();
        reply = [413];
        await user.upload(field, picture());
        expect(await screen.findByText("tee.png is larger than 10 MB.")).toBeVisible();
    });

    test("saving waits until a picture has arrived", async () => {
        let arrive = () => {};
        const api = fakeManageApi({ overrides: {
            "POST /uploads": () => new Promise(resolve => { arrive = () => resolve([200, { name: "late.png", url: "/uploaded_files/late.png" }]); }),
        } });
        const { user } = openAsOwner("/manage/press-releases/1");

        await user.upload(await screen.findByLabelText(/^Picture/), picture());
        await user.click(screen.getByRole("button", save));
        expect(api.sent("PUT /api/manage/press-releases/1")).toEqual([]);
        arrive();
        await screen.findByRole("img", { name: "Chosen picture" });
        await user.click(screen.getByRole("button", save));

        await screen.findByText(/is saved/);
        expect(api.sent("PUT /api/manage/press-releases/1")[0]).toMatchObject({ mediaPath: "late.png" });
    });
});

describe("the simple sections", () => {
    test.each([
        ["brands", "Brands", "Edit brand"], ["tags", "Tags", "Edit tag"], ["event-locations", "Event locations", "Edit event location"],
        ["appointments", "Appointments", "Edit appointment"], ["media", "Media", "Edit media file"], ["banners", "Banners", "Edit banner"],
        ["press-releases", "Press releases", "Edit press release"], ["blog-categories", "Blog categories", "Edit blog category"],
        ["blog-posts", "Blog posts", "Edit blog post"], ["events", "Events", "Edit event"],
    ])("%s open as a list and as a form", async (path, title, edit) => {
        fakeManageApi();
        const errors = vi.spyOn(console, "error");
        const { user } = openAsOwner(`/manage/${path}`);

        expect(await heading(title)).toBeVisible();
        const row = (await screen.findAllByRole("row"))[1]!;
        await user.click(within(row).getAllByRole("link")[0]!);

        expect(await heading(edit)).toBeVisible();
        expect(await screen.findByRole("button", save)).toBeVisible();
        expect(errors).not.toHaveBeenCalled();
        errors.mockRestore();
    });
});
