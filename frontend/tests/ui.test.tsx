import { act, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useState } from "react";
import { MemoryRouter, useLocation } from "react-router";
import { describe, expect, test, vi } from "vitest";
import { App } from "../src/App";
import { Button } from "../src/ui/Button";
import { Dialog } from "../src/ui/Dialog";
import { Choice, Field } from "../src/ui/Field";
import { Pager } from "../src/ui/Pager";
import { Table } from "../src/ui/Table";
import { fakeApi } from "./fakeApi";

describe("Field", () => {
    test("connects label, help and error with the input", () => {
        render(<Field label="Price" name="price" help="Including VAT" error="Enter a number" />);

        const input = screen.getByRole("textbox", { name: "Price" });
        expect(input).toHaveAccessibleDescription("Including VAT Enter a number");
        expect(input).toBeInvalid();
        expect(input).toBeRequired();
    });

    test("without help and error it describes nothing", () => {
        render(<Field label="Price" name="price" optional />);

        const input = screen.getByRole("textbox", { name: "Price" });
        expect(input).not.toHaveAttribute("aria-describedby");
        expect(input).toBeValid();
        expect(input).not.toBeRequired();
    });

    test("two fields with one name keep their own labels", () => {
        render(<><Field label="Title" name="title" /><Field label="Title in Greek" name="title" /></>);

        expect(screen.getByLabelText("Title")).not.toBe(screen.getByLabelText("Title in Greek"));
    });

    test("can be a list or a longer text", () => {
        render(<>
            <Field as="select" label="Brand" name="brand" help="Who makes it"><option>Aurora</option></Field>
            <Field as="textarea" label="Description" name="description" error="Too long" />
        </>);

        expect(screen.getByRole("combobox", { name: "Brand" })).toHaveAccessibleDescription("Who makes it");
        expect(screen.getByRole("textbox", { name: "Description" })).toHaveAccessibleDescription("Too long");
    });

    test("keeps a description that comes from outside", () => {
        render(<><p id="hint">In euros</p><Field label="Price" name="price" aria-describedby="hint" help="Including VAT" /></>);

        expect(screen.getByLabelText("Price")).toHaveAccessibleDescription("In euros Including VAT");
    });
});

describe("Choice", () => {
    test("connects help and error, and passes on its place in the form", () => {
        render(<Choice type="checkbox" className="sm:col-span-2" help="Customers see it" error="Choose a category first">Published</Choice>);

        const box = screen.getByRole("checkbox", { name: "Published" });
        expect(box).toHaveAccessibleDescription("Customers see it Choose a category first");
        expect(box).toBeInvalid();
        expect(box.closest(".sm\\:col-span-2")).not.toBeNull();
    });
});

describe("Button", () => {
    test("a busy button blocks a second click and keeps the focus", async () => {
        const user = userEvent.setup();
        const saved = vi.fn();
        function Save() {
            const [busy, setBusy] = useState(false);
            return <Button busy={busy} onClick={() => { saved(); setBusy(true); }}>Save</Button>;
        }
        render(<Save />);

        await user.dblClick(screen.getByRole("button", { name: "Save" }));

        expect(saved).toHaveBeenCalledTimes(1);
        expect(screen.getByRole("button", { name: "Save" })).toHaveFocus();
        expect(screen.getByRole("button", { name: "Save" })).toHaveAttribute("aria-disabled", "true");
    });

    test("a busy button does not send its form, not even with Enter", async () => {
        const user = userEvent.setup();
        const sent = vi.fn((event: React.FormEvent) => event.preventDefault());
        render(<form onSubmit={sent}><Field label="Title" name="title" /><Button busy>Save</Button></form>);

        await user.type(screen.getByLabelText("Title"), "Tee{Enter}");
        await user.click(screen.getByRole("button", { name: "Save" }));

        expect(sent).not.toHaveBeenCalled();
    });
});

describe("Dialog", () => {
    function Page() {
        const [open, setOpen] = useState(false);
        return <>
            <Button onClick={() => setOpen(true)}>Delete</Button>
            {open && <Dialog title="Delete this product?" onClose={() => setOpen(false)}><Button variant="danger">Yes</Button></Dialog>}
        </>;
    }

    test.each([
        ["Escape", (user: ReturnType<typeof userEvent.setup>) => user.keyboard("{Escape}")],
        ["its button", (user: ReturnType<typeof userEvent.setup>) => user.click(screen.getByRole("button", { name: "Close" }))],
    ])("closes with %s and gives the focus back", async (_, close) => {
        const user = userEvent.setup();
        render(<Page />);
        await user.click(screen.getByRole("button", { name: "Delete" }));
        expect(screen.getByRole("dialog", { name: "Delete this product?" })).toBeVisible();

        await close(user);

        await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
        expect(screen.getByRole("button", { name: "Delete" })).toHaveFocus();
    });
});

describe("Dialog while its action runs", () => {
    /** Asks, sends, and shows the refusal inside. */
    function Question() {
        const [open, setOpen] = useState(false);
        const [busy, setBusy] = useState(false);
        return <>
            <Button onClick={() => setOpen(true)}>Delete</Button>
            {open && (
                <Dialog title="Delete this product?" busy={busy} onClose={() => setOpen(false)}>
                    <Button busy={busy} onClick={() => setBusy(true)}>Yes</Button>
                    <Button onClick={() => setBusy(false)}>Fail</Button>
                    {!busy && <p>Not deleted yet</p>}
                </Dialog>
            )}
        </>;
    }
    async function openBusy() {
        const user = userEvent.setup();
        render(<Question />);
        await user.click(screen.getByRole("button", { name: "Delete" }));
        await user.click(screen.getByRole("button", { name: "Yes" }));
        return user;
    }
    // The "close" event of a dialog arrives late.
    const settled = () => act(() => new Promise(resolve => setTimeout(resolve, 20)));

    test.each([
        ["Escape", ["{Escape}"]],
        ["Escape twice, which browsers let through", ["{Escape}", "{Escape}"]],
    ])("it stays open with %s, and closes afterwards", async (_, keys) => {
        const user = await openBusy();

        for (const key of keys) await user.keyboard(key);
        await settled();
        expect(screen.getByRole("dialog")).toHaveAttribute("open");

        await user.click(screen.getByRole("button", { name: "Fail" }));
        expect(within(screen.getByRole("dialog")).getByText("Not deleted yet")).toBeVisible();
        await user.keyboard("{Escape}");
        await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
        expect(screen.getByRole("button", { name: "Delete" })).toHaveFocus();
    });

    test("it stays open with its Close button", async () => {
        const user = await openBusy();

        await user.click(screen.getByRole("button", { name: "Close" }));
        await settled();

        expect(screen.getByRole("dialog")).toHaveAttribute("open");
    });
});

test("a dialog whose parent does not want to close it is shown again", async () => {
    const asked = vi.fn();
    render(<Dialog title="Edit" onClose={asked}><Field label="Title" name="title" /></Dialog>);
    const user = userEvent.setup();

    // Browsers let the second one through without asking.
    await user.keyboard("{Escape}");
    await user.keyboard("{Escape}");
    await waitFor(() => expect(asked).toHaveBeenCalledTimes(2));

    await waitFor(() => expect(screen.getByRole("dialog")).toHaveAttribute("open"));
});

test("a dialog puts the focus on the marked field", () => {
    render(<Dialog title="New brand" onClose={() => {}}><Field label="Title" name="title" data-autofocus /></Dialog>);

    expect(screen.getByLabelText("Title")).toHaveFocus();
});

test("Escape closes only the dialog on top", async () => {
    const outer = vi.fn(), inner = vi.fn();
    function Editor() {
        const [asking, setAsking] = useState(false);
        return (
            <Dialog title="Edit" onClose={outer}>
                <Button onClick={() => setAsking(true)}>Delete</Button>
                {asking && <Dialog title="Delete?" onClose={inner}>Sure?</Dialog>}
            </Dialog>
        );
    }
    render(<Editor />);
    const user = userEvent.setup();
    await user.click(screen.getByRole("button", { name: "Delete" }));

    await user.keyboard("{Escape}");

    await waitFor(() => expect(inner).toHaveBeenCalledTimes(1));
    expect(outer).not.toHaveBeenCalled();
});

test("closing the window for choosing a file does not close the dialog around it", () => {
    const closed = vi.fn();
    render(<Dialog title="New picture" onClose={closed}><Field label="Picture" name="picture" type="file" /></Dialog>);

    // Browsers send this one from the input, and it bubbles.
    fireEvent(screen.getByLabelText("Picture"), new Event("cancel", { bubbles: true }));

    expect(closed).not.toHaveBeenCalled();
});

describe("Pager", () => {
    function Address() {
        return <output>{useLocation().search}</output>;
    }

    test("keeps the other values of the address", async () => {
        const user = userEvent.setup();
        render(<MemoryRouter initialEntries={["/?q=tee&attribute=Red&attribute=M&page=2"]}><Pager page={2} totalPages={3} /><Address /></MemoryRouter>);

        await user.click(screen.getByRole("link", { name: "Next" }));

        expect(screen.getByRole("status")).toHaveTextContent("?q=tee&attribute=Red&attribute=M&page=3");
    });

    test("offers only pages that exist", () => {
        const pager = (page: number, totalPages: number) => <MemoryRouter><Pager page={page} totalPages={totalPages} /></MemoryRouter>;
        const { rerender } = render(pager(1, 2));
        expect(screen.queryByRole("link", { name: "Previous" })).toBeNull();

        rerender(pager(2, 2));
        expect(screen.queryByRole("link", { name: "Next" })).toBeNull();

        rerender(pager(1, 1));
        expect(screen.queryByRole("navigation")).toBeNull();
    });
});

test.each([[2, 1, 1], [5, 3, 3], [2, 0, 1]])("page %i of %i leads back to page %i", (page, totalPages, last) => {
    render(<MemoryRouter initialEntries={[`/?q=tee&page=${page}`]}><Pager page={page} totalPages={totalPages} /></MemoryRouter>);

    expect(screen.getAllByRole("link").map(link => link.getAttribute("href"))).toEqual([`/?q=tee&page=${last}`]);
});

test("two columns may have the same title", () => {
    const complaints = vi.spyOn(console, "error").mockImplementation(() => {});
    render(<Table caption="Brands" rows={[{ id: 1 }]} rowKey={row => row.id} columns={[
        { title: "Title", cell: () => "Aurora" }, { title: "", cell: () => "Edit" }, { title: "", cell: () => "Delete" },
    ]} />);

    expect(complaints).not.toHaveBeenCalled();
    complaints.mockRestore();
});

test("a table names its columns and rows", () => {
    const rows = [{ id: 7, title: "Pelagos Runner", price: "€109.00" }];
    render(<Table caption="Products" rows={rows} rowKey={row => row.id} columns={[
        { title: "Product", cell: row => row.title },
        { title: "Price", cell: row => row.price, numeric: true },
    ]} />);

    const table = screen.getByRole("table", { name: "Products" });
    expect(within(table).getAllByRole("columnheader").map(h => h.textContent)).toEqual(["Product", "Price"]);
    expect(within(table).getByRole("rowheader", { name: "Pelagos Runner" })).toBeVisible();
    // The name of the column is repeated in the cell for narrow screens, but not for screen readers.
    expect(within(table).getByRole("cell", { name: "€109.00" })).toBeVisible();
});

describe("category menu", () => {
    const category = (id: number, title: string, children: unknown[] = []) => ({ id, title, children });
    async function openMenu() {
        fakeApi({
            "GET /categories": () => [200, [
                category(1, "Gift cards"),
                category(2, "Fashion", [
                    category(3, "Hats"),
                    category(4, "Clothing", [category(5, "Shoes"), category(6, "Tops", [category(7, "T-Shirts")])]),
                ]),
            ]],
        });
        render(<MemoryRouter><App /></MemoryRouter>);
        const user = userEvent.setup();
        await user.click(screen.getByRole("button", { name: "All categories" }));
        return { user, menu: within(await screen.findByRole("navigation", { name: "Categories" })) };
    }

    test("links the lowest categories on every level, and only those", async () => {
        const { menu } = await openMenu();

        await menu.findByRole("link", { name: "T-Shirts" });
        expect(menu.getAllByRole("link").map(link => `${link.textContent} ${link.getAttribute("href")}`)).toEqual([
            "Gift cards /category/1", "Hats /category/3", "Shoes /category/5", "T-Shirts /category/7",
        ]);
        expect(menu.getByText("Clothing")).toBeVisible();
    });

    test("closes with Escape and gives the focus back", async () => {
        const { user, menu } = await openMenu();
        await menu.findByRole("link", { name: "Hats" });
        await user.tab();
        expect(menu.getByRole("link", { name: "Gift cards" })).toHaveFocus();

        await user.keyboard("{Escape}");

        expect(screen.queryByRole("navigation", { name: "Categories" })).toBeNull();
        expect(screen.getByRole("button", { name: "All categories" })).toHaveFocus();
    });

    test("closes when the visitor goes on elsewhere", async () => {
        const { user, menu } = await openMenu();
        await menu.findByRole("link", { name: "Hats" });

        await user.click(screen.getByRole("combobox", { name: "Search products" }));

        expect(screen.queryByRole("navigation", { name: "Categories" })).toBeNull();
        expect(screen.getByRole("combobox", { name: "Search products" })).toHaveFocus();
    });
});

test("a message does not cover the button that caused it", async () => {
    const scrolled = vi.fn();
    // jsdom has no layout and so no such method.
    Element.prototype.scrollIntoView = function (options) { scrolled(this, options); };
    // Two lines of text on a phone.
    const height = vi.spyOn(HTMLElement.prototype, "offsetHeight", "get").mockReturnValue(96);
    fakeApi();
    render(<MemoryRouter><App /></MemoryRouter>);
    const user = userEvent.setup();
    const add = await screen.findByRole("button", { name: "Add Aurora One to cart" });

    await user.click(add);
    await screen.findByText(/is in your cart/);

    expect(scrolled).toHaveBeenLastCalledWith(add, { block: "nearest" });
    expect(document.documentElement.style.scrollPaddingBottom).toBe("112px");
    height.mockRestore();
    Reflect.deleteProperty(Element.prototype, "scrollIntoView");
});

describe("content policy", () => {
    const files = import.meta.glob<string>(["../nginx.conf", "../index.html", "../src/**/*.tsx"], { query: "?raw", import: "default", eager: true });
    const nginx = files["../nginx.conf"]!;

    test("nginx only allows what comes from the shop itself, with every answer", () => {
        const policies = nginx.match(/^.*Content-Security-Policy.*$/gm)!;
        expect(policies).toHaveLength(1);
        expect(policies[0]).toMatch(/^ {4}add_header .*default-src 'self'.*frame-ancestors 'none'" always;$/);
        expect(policies[0]).not.toMatch(/unsafe|\*/);
        // A header of its own in a location would drop those of the server.
        expect(nginx).not.toMatch(/^ {8,}add_header/m);
    });

    test("no page brings a script or style of its own, which the browser would ignore", () => {
        expect(files["../index.html"]).not.toMatch(/<script(?![^>]*\ssrc=)|<style|\son[a-z]+=|\sstyle=/);
        const inHtml = Object.entries(files).filter(([, source]) => /dangerouslySetInnerHTML|<style\b/.test(source)).map(([file]) => file);
        expect(inHtml).toEqual([]);
    });
});

test("only colours of the design are used, because Tailwind silently leaves out all others", () => {
    const sources = import.meta.glob<string>("../src/**/*.tsx", { query: "?raw", import: "default", eager: true });
    expect(Object.keys(sources).length).toBeGreaterThan(20);

    const foreign = Object.entries(sources).flatMap(([file, source]) =>
        [...source.matchAll(/\b(?:text|bg|border|outline|decoration|divide|fill|stroke)-(?:white|black|[a-z]+-(?:50|[1-9]00|950))\b/g)].map(([name]) => `${file}: ${name}`));
    expect(foreign).toEqual([]);
});
