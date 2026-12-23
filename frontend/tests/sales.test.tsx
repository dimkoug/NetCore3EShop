import { act, fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, test, vi } from "vitest";
import { hub } from "./fakeHub";
import { fakeManageApi, rememberOwner } from "./fakeManageApi";
import { open, openAsOwner } from "./openManage";

const heading = (name: string) => screen.findByRole("heading", { level: 1, name });
const button = (name: string) => screen.getByRole("button", { name });
const save = "Save";
const part = (name: string) => within(screen.getByRole("group", { name }));
/** The row of a table, as its texts. */
const row = async (name: RegExp) => within(await screen.findByRole("row", { name })).getAllByRole("cell").map(cell => cell.querySelector("div")!.textContent);

describe("orders", () => {
    test("can be searched and show who ordered when, in UTC, and names with HTML as text", async () => {
        const api = fakeManageApi();
        const { user, address } = openAsOwner("/manage/orders");

        const [placed, customer, total] = await row(/Order 12/);
        expect(placed).toMatch(/20 Dec 2026.*22:30/);
        expect([customer, total]).toEqual(["Eleni Demou <b>", "€641.90"]);

        const search = screen.getByRole("searchbox", { name: "Search orders" });
        expect(search).toHaveAttribute("placeholder", "Search by name, email or number");
        await user.type(search, "phone@{Enter}");
        await waitFor(() => expect(screen.queryByRole("link", { name: "Order 12" })).toBeNull());
        expect(screen.getByRole("link", { name: "Order 13" })).toBeVisible();
        expect(address()).toBe("/manage/orders?q=phone%40");
        expect(api.calls()).toContain("GET /api/manage/orders?q=phone%40");
    });

    test("show what was ordered and how the total comes about", async () => {
        fakeManageApi();
        openAsOwner("/manage/orders/12");

        const contents = within(await screen.findByRole("region", { name: "Products" }));
        expect(contents.getAllByRole("row").map(r => r.textContent)).toEqual([
            "2 × Aurora One€700.00", "1 × Logo TeeGift", "Welcome−€68.00", "Delivery, next day€9.90", "Total€641.90",
            "To be paid by bank transfer, after €41.90 credit€600.00",
        ]);
        expect(contents.getByText("Also used: Free tee, Money back")).toBeVisible();
        expect(contents.queryByRole("textbox")).toBeNull();
    });

    test("an address can be corrected without touching the rest", async () => {
        const api = fakeManageApi();
        const before = structuredClone(api.stored.orders![0]);
        const { user } = openAsOwner("/manage/orders/12");

        await user.clear(await screen.findByLabelText("City"));
        await user.type(screen.getByLabelText("City"), "Patras");
        await user.click(button(save));

        expect(await screen.findByText("“Order 12” is saved.")).toBeVisible();
        expect(api.sent("PUT /api/manage/orders/12")).toEqual([{ ...before, city: "Patras" }]);
    });

    test("one without products has no contents, and its total can change", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/orders/13");

        await user.clear(await screen.findByLabelText("Total"));
        await user.type(screen.getByLabelText("Total"), "25.5");
        expect(screen.queryByRole("region", { name: "Products" })).toBeNull();
        await user.click(button(save));

        await screen.findByText("“Order 13” is saved.");
        expect(api.stored.orders![1]).toMatchObject({ orderTotal: 25.5 });
    });

    test("one that came by phone can be added", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/orders/new");

        for (const [label, text] of Object.entries({
            "First name": "Ada", "Last name": "Lovelace", Address: "1 Main St", "Zip code": "12345", City: "Athens", Email: "ada@example.com", Country: "Greece", Total: "10",
        })) await user.type(await screen.findByLabelText(label), text);
        await user.click(button(save));

        expect(await screen.findByText("“Order 14” is saved.")).toBeVisible();
        const [{ orderPlaced }] = api.sent("POST /api/manage/orders");
        expect(Math.abs(Date.parse(`${orderPlaced}Z`) - Date.now())).toBeLessThan(60_000);
    });
});

describe("customers", () => {
    test("can only be read and changed", async () => {
        fakeManageApi();
        const { router } = openAsOwner("/manage/customers");

        expect(await row(/ada@example.com/)).toEqual(["Gold", "3", "120", "€8.50"]);
        expect(screen.queryByRole("link", { name: /^Add/ })).toBeNull();
        expect(screen.queryByRole("button", { name: /^Delete/ })).toBeNull();

        await act(() => router.navigate("/manage/customers/1"));
        expect(await screen.findByRole("button", { name: save })).toBeVisible();
        expect(screen.queryByRole("button", { name: "Save and add another" })).toBeNull();
        expect(screen.queryByRole("button", { name: "Delete" })).toBeNull();

        await act(() => router.navigate("/manage/customers/new"));
        expect(await heading("Page not found")).toBeVisible();
        await act(() => router.navigate("/manage"));
        expect(await screen.findByRole("link", { name: "Add offer" })).toBeVisible();
        expect(screen.queryByRole("link", { name: "Add customer" })).toBeNull();
    });

    test("an empty list does not offer to add one", async () => {
        const api = fakeManageApi();
        api.stored.customers!.length = 0;
        openAsOwner("/manage/customers");

        expect(await screen.findByText("No customers yet")).toBeVisible();
        expect(screen.queryByRole("link", { name: /^Add/ })).toBeNull();
    });

    test("get groups, a birthday, and points and credit as a change", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/customers/1");

        expect(await screen.findByText("ada@example.com has 120 points and €8.50 credit.")).toBeVisible();
        await user.type(screen.getByLabelText(/^Groups/), ", B2B");
        fireEvent.change(screen.getByLabelText(/^Birthday/), { target: { value: "1991-06-02" } });
        const points = screen.getByLabelText(/^Add points/), credit = screen.getByLabelText(/^Add credit/);
        await user.clear(points);
        await user.type(points, "-20");
        await user.clear(credit);
        await user.type(credit, "-1.5");
        await user.click(button("Save and keep editing"));

        // The change is made once, and the form starts again from nothing.
        expect(await screen.findByText("ada@example.com has 100 points and €7.00 credit.")).toBeVisible();
        expect(screen.getByLabelText(/^Add points/)).toHaveValue(0);
        expect(api.stored.customers![0]).toMatchObject({ groups: "Gold, B2B", birthday: "1991-06-02" });
    });

    test("an empty change is no change, and too much is refused with the reason", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/customers/2");

        const points = await screen.findByLabelText(/^Add points/);
        await user.clear(points);
        await user.type(points, "-1");
        await user.click(button(save));
        expect(await screen.findByRole("alert")).toHaveTextContent("Points cannot be negative.");
        await user.clear(points);
        await user.click(button(save));

        await screen.findByText("“bob@example.com” is saved.");
        expect(api.sent("PUT /api/manage/customers/2")[1]).toMatchObject({ pointsChange: 0, creditChange: 0, birthday: null });
    });
});

describe("offers", () => {
    test("say what they do, how they start, and lead to the ready-made ones", async () => {
        fakeManageApi();
        const { user } = openAsOwner("/manage/offers");

        const [summary, activated, start] = await row(/^Welcome/);
        expect([summary, activated]).toEqual(["10% off", "With a coupon code: WELCOME10"]);
        // As stored: the time of the shop, whatever that of the browser is.
        expect(start).toMatch(/23 Dec 2026.*(00|12):00/);

        await user.click(screen.getByRole("link", { name: "Choose one of the ready-made offers" }));
        expect(await heading("Ready-made offers")).toBeVisible();
    });

    test("show only the fields that the type uses", async () => {
        fakeManageApi();
        const { user } = openAsOwner("/manage/offers/new");
        const type = await screen.findByLabelText("Type");
        const shown = (label: RegExp) => screen.queryByLabelText(label) !== null;
        const seen = async (name: string) => {
            await user.selectOptions(type, name);
            return {
                discount: shown(/^Discount/), value: shown(/^Percentage or amount/), steps: shown(/^Steps/), buy: shown(/^Products to buy/),
                get: shown(/^Products that get the discount/), once: shown(/^Only once per order/), delivery: shown(/^Way of delivery/),
                required: screen.queryByRole("group", { name: "What has to be bought" }) !== null,
                rewarded: screen.queryByRole("group", { name: "What gets the discount, or the gift" }) !== null,
            };
        };
        const none = { discount: false, value: false, steps: false, buy: false, get: false, once: false, delivery: false, required: false, rewarded: false };

        expect(await seen("Discount on products")).toEqual({ ...none, discount: true, value: true, steps: true, rewarded: true });
        expect(await seen("Buy some, get some free or cheaper")).toEqual({ ...none, value: true, buy: true, get: true, once: true, rewarded: true });
        expect(await seen("Bundle: a discount when bought together")).toEqual({ ...none, discount: true, value: true, once: true, required: true });
        expect(await seen("Buy one thing, get others cheaper")).toEqual({ ...none, discount: true, value: true, once: true, required: true, rewarded: true });
        expect(await seen("Free gift")).toEqual({ ...none, once: true, required: true, rewarded: true });
        expect(await seen("Mix and match: any few for one price")).toEqual({ ...none, value: true, buy: true, once: true, rewarded: true });
        expect(await seen("Discount on the whole cart")).toEqual({ ...none, discount: true, value: true, steps: true });
        expect(await seen("Cashback: credit for a later order")).toEqual({ ...none, discount: true, value: true });
        expect(await seen("Cheaper or free delivery")).toEqual({ ...none, discount: true, value: true, delivery: true });
        expect(await seen("Reward for bringing in a new customer")).toEqual({ ...none, value: true });
    });

    test("show only the conditions that the audience and the activation use", async () => {
        fakeManageApi();
        const { user } = openAsOwner("/manage/offers/new");
        const audience = await screen.findByLabelText("For"), activated = screen.getByLabelText("Activated");
        const extra = ["Customer group", "Hours without a change", "Coupon code", "Customers", "Points it costs", "Payment method"];
        const shown = () => extra.filter(label => screen.queryByLabelText(label) ?? screen.queryByRole("group", { name: label }));

        expect(shown()).toEqual([]);
        await user.selectOptions(audience, "A customer group");
        expect(shown()).toEqual(["Customer group"]);
        await user.selectOptions(audience, "Visitors who come back to an abandoned cart");
        expect(shown()).toEqual(["Hours without a change"]);
        await user.selectOptions(audience, "Everyone");
        for (const [choice, label] of [["With a coupon code", "Coupon code"], ["For selected customers", "Customers"], ["By paying with points", "Points it costs"],
            ["By choosing a payment method", "Payment method"]] as const) {
            await user.selectOptions(activated, choice);
            expect(shown()).toEqual([label]);
        }
        await user.selectOptions(activated, "With a single-use voucher");
        expect(shown()).toEqual([]);
    });

    test("hidden conditions are not sent", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/offers/new");

        await user.type(await screen.findByLabelText("Title"), "Ten");
        await user.type(screen.getByLabelText("Description"), "Ten percent");
        fireEvent.change(screen.getByLabelText("Starts at"), { target: { value: "2027-01-02T10:00" } });
        fireEvent.change(screen.getByLabelText("Ends at"), { target: { value: "2027-02-02T10:00" } });
        await user.selectOptions(screen.getByLabelText("Type"), "Bundle: a discount when bought together");
        await user.click(await part("What has to be bought").findByRole("checkbox", { name: "Tag 1" }));
        await user.selectOptions(screen.getByLabelText("For"), "A customer group");
        await user.type(screen.getByLabelText("Customer group"), "Gold");
        await user.selectOptions(screen.getByLabelText("Activated"), "With a coupon code");
        await user.type(screen.getByLabelText("Coupon code"), "OLD");
        await user.type(screen.getByLabelText("Percentage or amount"), "10");

        await user.selectOptions(screen.getByLabelText("Type"), "Discount on the whole cart");
        await user.selectOptions(screen.getByLabelText("For"), "Everyone");
        await user.selectOptions(screen.getByLabelText("Activated"), "Automatically");
        await user.click(button(save));

        await screen.findByText("“Ten” is saved.");
        expect(api.sent("POST /api/manage/offers")).toEqual([{
            title: "Ten", description: "Ten percent", startDate: "2027-01-02T10:00:00", endDate: "2027-02-02T10:00:00", type: "Basket", discount: "Percentage", value: 10,
            tiers: null, minQuantity: 0, minSpend: 0, audience: "Everyone", activation: "Automatic", usesPerCustomer: null, maxUses: null, published: false, deleted: false,
        }]);
    });

    test("a new one starts today and lasts a month", async () => {
        fakeManageApi();
        vi.setSystemTime(new Date(2027, 0, 5, 9, 30));
        openAsOwner("/manage/offers/new");

        expect(await screen.findByLabelText("Starts at")).toHaveValue("2027-01-05T00:00");
        expect(screen.getByLabelText("Ends at")).toHaveValue("2027-02-05T00:00");
        vi.useRealTimers();
    });

    test("an unchanged one stays as it is", async () => {
        const api = fakeManageApi();
        const before = structuredClone(api.stored.offers);
        const { user, router } = openAsOwner("/manage");

        for (const { id } of before!) {
            await act(() => router.navigate(`/manage/offers/${id}`));
            await user.click(await screen.findByRole("button", { name: save }));
            await waitFor(() => expect(router.state.location.pathname).toBe("/manage/offers"));
        }
        expect(api.stored.offers).toEqual(before);
    });

    test("special prices are only shown for offers that have them", async () => {
        fakeManageApi();
        const { router } = openAsOwner("/manage/offers/1");
        expect(await screen.findByLabelText("Type")).toHaveDisplayValue("Special price per product");
        expect(await screen.findByRole("region", { name: "Special prices" })).toBeVisible();

        await act(() => router.navigate("/manage/offers/2"));
        expect(await screen.findByLabelText("Type")).toHaveDisplayValue("Discount on the whole cart");
        expect(screen.queryByRole("region", { name: "Special prices" })).toBeNull();
    });

    test("customers are chosen by their email address", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/offers/2");

        await user.selectOptions(await screen.findByLabelText("Activated"), "For selected customers");
        await user.click(button(save));
        expect(await screen.findByRole("alert")).toHaveTextContent("Select the customers.");
        await user.type(screen.getByRole("searchbox", { name: "Customers" }), "bob");
        await user.click(await screen.findByRole("button", { name: "bob@example.com" }));
        await user.click(button(save));

        await screen.findByText("“Welcome” is saved.");
        expect(api.stored.offers![1]).toMatchObject({ activation: "AssignedCustomer", customerIds: [2], code: null });
    });

    test("steps replace the one percentage", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/offers/2");

        const value = await screen.findByLabelText("Percentage or amount");
        await user.clear(value);
        expect(value).toBeRequired();
        await user.type(screen.getByLabelText(/^Steps/), "100: 5, 200: 10");
        expect(value).not.toBeRequired();
        await user.click(button(save));

        await screen.findByText("“Welcome” is saved.");
        expect(api.sent("PUT /api/manage/offers/2")[0]).toMatchObject({ value: 0, tiers: "100: 5, 200: 10" });
    });
});

describe("ready-made offers", () => {
    test("open a form that is filled in and says what is left to do", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/offers/templates");

        expect(await screen.findByRole("heading", { level: 2, name: "Quantity" })).toBeVisible();
        await user.click(screen.getByRole("link", { name: "Use Flash sale" }));

        expect(await heading("New offer")).toBeVisible();
        expect(await screen.findByText("Choose the products, categories, brands or tags that get the discount.")).toBeVisible();
        expect(screen.getByLabelText("Title")).toHaveValue("Flash sale");
        expect(screen.getByLabelText("Starts at")).toHaveValue("2026-12-23T14:05");
        await user.click(await screen.findByRole("checkbox", { name: "Tag 3" }));
        await user.click(button(save));

        await screen.findByText("“Flash sale” is saved.");
        expect(api.stored.offers!.at(-1)).toMatchObject({ type: "ItemDiscount", value: 30, published: true, rewardedTags: [3], endDate: "2026-12-24T14:05" });
    });

    test.each(["Tiered quantity discount", "Cheapest item discount"])("%s can be saved as it is", async title => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/offers/templates");

        await user.click(await screen.findByRole("link", { name: `Use ${title}` }));
        await user.click(await screen.findByRole("button", { name: save }));

        await screen.findByText(`“${title}” is saved.`);
        expect(api.stored.offers!.at(-1)).toMatchObject({ title });
    });

    test("can be loaded again after a failure", async () => {
        let fail = true;
        fakeManageApi({ overrides: { "GET /offers/templates": () => fail ? [500] : [200, []] } });
        const { user } = openAsOwner("/manage/offers/templates");

        await screen.findByRole("alert");
        fail = false;
        await user.click(button("Try again"));

        await waitFor(() => expect(screen.queryByRole("alert")).toBeNull());
    });
});

describe("special prices", () => {
    const panel = async () => within(await screen.findByRole("region", { name: "Special prices" }));

    test("are listed, added, changed and removed", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/offers/1");
        const prices = await panel();
        expect((await row(/Product 1/)).join(" ")).toMatch(/1,299\.50.*999\.00/);

        await user.type(prices.getByRole("searchbox", { name: "Product" }), "Product 2");
        await user.click(await prices.findByRole("button", { name: "Product 2" }));
        await user.type(prices.getByLabelText("Special price in euros"), "19.90");
        await user.click(prices.getByRole("button", { name: "Save price" }));
        expect(await prices.findByRole("row", { name: /Product 2.*19\.90/ })).toBeVisible();
        expect(api.sent("PUT /api/manage/offers/1/prices/2")).toEqual([{ price: 19.9 }]);
        expect(prices.getByLabelText("Special price in euros")).toHaveValue(null);

        await user.click(prices.getByRole("button", { name: "Change the price of Product 1" }));
        const price = prices.getByLabelText("Special price in euros");
        expect(price).toHaveValue(999);
        await user.clear(price);
        await user.type(price, "2000");
        await user.click(prices.getByRole("button", { name: "Save price" }));
        expect(await prices.findByRole("alert")).toHaveTextContent("has to be below the normal price");

        await user.click(prices.getByRole("button", { name: "Remove the price of Product 1" }));
        await waitFor(() => expect(prices.queryByRole("row", { name: /Product 1\b/ })).toBeNull());
    });

    test("ask for a product, and other offers have none", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/offers/1");
        const prices = await panel();
        await user.type(prices.getByLabelText("Special price in euros"), "5");
        await user.click(prices.getByRole("button", { name: "Save price" }));
        expect(await prices.findByRole("alert")).toHaveTextContent("Choose a product.");
        expect(api.calls().filter(c => c.startsWith("PUT"))).toEqual([]);
    });

    test("are a type that a new offer can have", async () => {
        fakeManageApi();
        const { user } = openAsOwner("/manage/offers/new");
        await user.selectOptions(await screen.findByLabelText("Type"), "Special price per product");
        expect(screen.getByLabelText("Type")).toHaveValue("SpecialPrices");
        expect(screen.queryByRole("region", { name: "Special prices" })).toBeNull();
    });
});

describe("loyalty levels", () => {
    test("are listed, and one can be added", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/loyalty-levels");
        expect((await row(/Gold/))[0]).toMatch(/500/);

        await user.click(screen.getAllByRole("link", { name: "Add loyalty level" })[0]!);
        await user.type(await screen.findByLabelText("Title"), "Platinum");
        await user.type(screen.getByLabelText("Spent within a year"), "2000.50");
        await user.click(button("Save"));

        await waitFor(() => expect(api.sent("POST /api/manage/loyalty-levels")).toEqual([{ title: "Platinum", minSpend: 2000.5 }]));
    });
});

describe("vouchers", () => {
    test("are listed with their use, and more can be made once per click", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/offers/3");

        const vouchers = within(await screen.findByRole("region", { name: "Vouchers" }));
        expect(await vouchers.findByText(/1 of 2 can still be used/)).toBeVisible();
        expect((await row(/USED1/))[0]).toMatch(/21 Dec 2026.*0?9:05/);
        expect(await row(/FREE1/)).toEqual(["Not used"]);

        await user.clear(vouchers.getByLabelText("New codes"));
        await user.type(vouchers.getByLabelText("New codes"), "3");
        await user.dblClick(vouchers.getByRole("button", { name: "Generate vouchers" }));

        expect(await vouchers.findByText("3 vouchers are ready.")).toBeVisible();
        expect(await vouchers.findByRole("row", { name: /NEW5/ })).toBeVisible();
        expect(api.sent("POST /api/manage/offers/3/vouchers")).toEqual([{ count: 3 }]);
    });

    test("a refusal and a failed load are not hidden", async () => {
        let fail = true;
        fakeManageApi({ overrides: {
            "GET /offers/3/vouchers": () => fail ? [500] : [200, []],
            "POST /offers/3/vouchers": () => [400, { detail: "Enter a number from 1 to 500." }],
        } });
        const { user } = openAsOwner("/manage/offers/3");

        await screen.findByText(/could not be loaded/);
        fail = false;
        await user.click(button("Try again"));
        await user.click(await screen.findByRole("button", { name: "Generate vouchers" }));

        expect(await screen.findByRole("alert")).toHaveTextContent("Enter a number from 1 to 500.");
    });

    test("can be emailed to a group or to everyone who wants them", async () => {
        const api = fakeManageApi();
        const { user } = openAsOwner("/manage/offers/3");
        const vouchers = within(await screen.findByRole("region", { name: "Vouchers" }));

        await user.type(await vouchers.findByLabelText("Only this group"), "Gold");
        await user.dblClick(vouchers.getByRole("button", { name: "Email vouchers" }));
        expect(await vouchers.findByText("1 customer gets an email with a voucher.")).toBeVisible();
        expect(api.sent("POST /api/manage/offers/3/vouchers/email")).toEqual([{ group: "Gold" }]);

        await user.clear(vouchers.getByLabelText("Only this group"));
        await user.click(vouchers.getByRole("button", { name: "Email vouchers" }));
        expect(await vouchers.findByText("3 customers get an email with a voucher.")).toBeVisible();
    });

    test("only offers with vouchers have them", async () => {
        const api = fakeManageApi();
        openAsOwner("/manage/offers/2");

        await screen.findByLabelText("Title");
        expect(screen.queryByRole("region", { name: "Vouchers" })).toBeNull();
        expect(api.calls()).not.toContain("GET /api/manage/offers/2/vouchers");
    });
});

describe("live orders", () => {
    const order = { orderId: 12, customerName: "Eleni <img src=x> Demou", total: 641.9 };
    const connected = (count = 1) => waitFor(() => expect(hub.open).toHaveLength(count), { timeout: 4000 });
    const announce = (next = order) => act(async () => hub.announce(next));

    test("a message on any page names the customer as text and leads to the order", async () => {
        fakeManageApi();
        const { user, address } = openAsOwner("/manage/tags");
        await connected();
        expect(hub.url).toBe("/api/hubs/orders");
        expect(hub.tokens).toEqual(["token-1"]);

        await announce();
        expect(screen.getByText("Eleni <img src=x> Demou, €641.90")).toBeVisible();
        expect(document.querySelector("img[src=x]")).toBeNull();
        await user.click(screen.getByRole("link", { name: "View order 12" }));

        expect(await heading("Edit order")).toBeVisible();
        expect(address()).toBe("/manage/orders/12");
        await waitFor(() => expect(screen.queryByText("New order 12")).toBeNull());
    });

    test("nothing is announced twice, also after it was closed or the connection was renewed", async () => {
        fakeManageApi();
        const { user } = openAsOwner("/manage/tags");
        await connected();

        await announce();
        await announce();
        expect(screen.getAllByText("New order 12")).toHaveLength(1);
        await user.click(button("Close the message about order 12"));
        expect(screen.queryByText("New order 12")).toBeNull();

        act(() => hub.closeAll());
        await connected();
        await announce();
        expect(screen.queryByText("New order 12")).toBeNull();
        await announce({ ...order, orderId: 13 });
        expect(screen.getByText("New order 13")).toBeVisible();
    });

    test("the same connection stays open from page to page, and ends with the area", async () => {
        fakeManageApi();
        const { router } = openAsOwner("/manage/tags");
        await connected();

        await act(() => router.navigate("/manage/brands"));
        await heading("Brands");
        await announce();
        expect(screen.getByText("New order 12")).toBeVisible();
        expect(hub.tokens).toHaveLength(1);

        await act(() => router.navigate("/"));
        await connected(0);
    });

    test("it connects again by itself, with a renewed token when the last one has expired", async () => {
        fakeManageApi();
        openAsOwner("/manage/tags");
        await connected();

        // From here on the token counts as expired, and the hub closes the connection.
        const now = Date.now();
        const clock = vi.spyOn(Date, "now").mockImplementation(() => now + 3_600_000);
        hub.down = true;
        act(() => hub.closeAll());
        await waitFor(() => expect(hub.tokens).toHaveLength(2), { timeout: 4000 });
        expect(hub.open).toHaveLength(0);
        hub.down = false;
        await connected();
        clock.mockRestore();

        expect(hub.tokens.at(-1)).not.toBe("token-1");
        expect(hub.tokens.at(-1)).toMatch(/^token-/);
    });

    test("a sign-in that is no longer accepted asks for a new one instead of trying for ever", async () => {
        fakeManageApi();
        hub.refused = true;
        const { user } = openAsOwner("/manage/tags/1");

        const dialog = within(await screen.findByRole("dialog", { name: "Sign in again" }));
        const tries = hub.tokens.length;
        await act(() => new Promise(done => setTimeout(done, 1500)));
        expect(hub.tokens).toHaveLength(tries);

        hub.refused = false;
        await user.type(dialog.getByLabelText("Password"), "Passw0rd!{Enter}");
        await connected();
    });

    test("a customer does not listen", async () => {
        fakeManageApi({ roles: ["Client"] });
        rememberOwner(["Client"]);
        open("/manage");

        await heading("Only for the owner of the shop");
        expect(hub.tokens).toEqual([]);
    });
});
