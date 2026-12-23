import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router";
import { afterEach, describe, expect, test, vi } from "vitest";
import { App } from "../src/App";
import { fakeApi } from "./fakeApi";
import { fakeManageApi } from "./fakeManageApi";
import { openAsOwner } from "./openManage";

function open(address: string) {
    render(<MemoryRouter initialEntries={[address]}><App /></MemoryRouter>);
    return userEvent.setup();
}

const session = { email: "ada@example.com", roles: ["Client"], accessToken: "token-1", refreshToken: "refresh-1", expiresAt: Date.now() + 3_600_000 };
function openSignedIn(address = "/account/security") {
    sessionStorage.setItem("session", JSON.stringify(session));
    return open(address);
}
const part = async (name: string) => within(await screen.findByRole("region", { name }));
const stored = () => JSON.parse(sessionStorage.getItem("session")!);

afterEach(() => { vi.restoreAllMocks(); });

test("a visitor has to sign in first and then comes back", async () => {
    fakeApi();
    const user = open("/account/security");

    await user.type(await screen.findByLabelText("Email"), "ada@example.com");
    await user.type(screen.getByLabelText("Password"), "Passw0rd!");
    await user.click(screen.getByRole("button", { name: "Sign in" }));

    expect(await screen.findByRole("heading", { level: 1, name: "Sign-in and security" })).toBeVisible();
});

test("the account page leads to it", async () => {
    fakeApi();
    openSignedIn("/account");

    expect(await screen.findByRole("link", { name: "Sign-in and security" })).toHaveAttribute("href", "/account/security");
});

describe("password", () => {
    async function change(user: ReturnType<typeof userEvent.setup>, current: string, next: string) {
        const form = await part("Password");
        await user.type(form.getByLabelText("Current password"), current);
        await user.type(form.getByLabelText("New password"), next);
        await user.click(form.getByRole("button", { name: "Save password" }));
        return form;
    }

    test("a new one keeps this browser signed in with new tokens", async () => {
        const api = fakeApi();
        const user = openSignedIn();

        const form = await change(user, "Passw0rd!", "An0ther-Passw0rd");

        expect(await form.findByRole("status")).toHaveTextContent("Your password is changed. All other devices are signed out.");
        expect(form.getByLabelText("New password")).toHaveValue("");
        expect(stored()).toMatchObject({ email: "ada@example.com", roles: ["Client"], accessToken: "renewed-1", refreshToken: "renewed-refresh-1" });
        await waitFor(() => expect(api.requests.at(-1)!.token).toBe("Bearer renewed-1"));
    });

    test("a wrong one is refused and nothing is lost", async () => {
        fakeApi();
        const user = openSignedIn();

        const form = await change(user, "wrong", "An0ther-Passw0rd");

        expect(await form.findByRole("alert")).toHaveTextContent("Incorrect password.");
        expect(form.getByLabelText("New password")).toHaveValue("An0ther-Passw0rd");
        expect(stored().accessToken).toBe("token-1");
    });

    test("the rules are shown while typing and what the server says stands at the field", async () => {
        fakeApi();
        const user = openSignedIn();

        const form = await change(user, "Passw0rd!", "Short1!");

        expect(form.getByText("At least 10 characters")).toHaveAttribute("data-met", "false");
        expect(await form.findByText("The password is too short.")).toBeVisible();
        expect(form.getByLabelText("New password")).toHaveAccessibleDescription("The password is too short.");
    });
});

test("when the sign-in has ended, it asks for a new one", async () => {
    fakeApi({ "PUT /account/security/password": () => [401] });
    const user = openSignedIn();
    const form = await part("Password");
    await user.type(form.getByLabelText("Current password"), "a");
    await user.type(form.getByLabelText("New password"), "b");
    await user.click(form.getByRole("button", { name: "Save password" }));

    expect(await screen.findByText("Please sign in again to continue.")).toBeVisible();
});

describe("email address", () => {
    test("a new one gets a link first", async () => {
        const api = fakeApi();
        const user = openSignedIn();
        const form = await part("Email address");

        expect(form.getByText("ada@example.com")).toBeVisible();
        await user.type(form.getByLabelText("New email address"), "ada@new.example");
        await user.type(form.getByLabelText("Password"), "Passw0rd!");
        await user.click(form.getByRole("button", { name: "Send link" }));

        expect(await form.findByRole("status")).toHaveTextContent("We have sent a link to ada@new.example. Your address changes when you open it.");
        expect(api.requests.find(r => r.call === "POST /api/account/security/email")!.body).toEqual({ newEmail: "ada@new.example", password: "Passw0rd!" });
    });

    test("the link asks once more, changes it and ends the sign-in here", async () => {
        const api = fakeApi();
        const user = openSignedIn("/confirm-email#userId=7&email=ada%2Bshop%40new.example&code=right");

        await user.click(await screen.findByRole("button", { name: "Use this address" }));

        expect(await within(screen.getByRole("main")).findByRole("status")).toHaveTextContent("Your email address is changed. Sign in with ada+shop@new.example from now on.");
        expect(api.requests.find(r => r.call === "POST /api/account/security/email/confirm")).toMatchObject({
            body: { userId: "7", email: "ada+shop@new.example", code: "right" }, token: null,
        });
        expect(sessionStorage.getItem("session")).toBeNull();
    });

    test("an old link is refused", async () => {
        fakeApi();
        const user = open("/confirm-email#userId=7&email=a%40b.c&code=old");
        await user.click(await screen.findByRole("button", { name: "Use this address" }));
        expect(await screen.findByRole("alert")).toHaveTextContent("Invalid token.");
    });

    test("the link of the welcome email confirms the address and keeps the sign-in", async () => {
        fakeApi();
        const user = openSignedIn("/confirm-email#userId=7&email=ada%40example.com&code=right&welcome=1");

        await user.click(await screen.findByRole("button", { name: "Confirm" }));

        expect(await screen.findByText("Your email address is confirmed.")).toBeVisible();
        expect(sessionStorage.getItem("session")).not.toBeNull();
    });

    test("a confirmed address needs no link", async () => {
        fakeApi();
        openSignedIn();
        expect(await (await part("Email address")).findByText("Confirmed")).toBeVisible();
        expect((await part("Email address")).queryByRole("button", { name: "Send the link again" })).toBeNull();
    });

    test("an address that is not confirmed gets the link again", async () => {
        const api = fakeApi({ "GET /account/security": () => [200, { twoFactor: false, recoveryCodesLeft: 0, emailConfirmed: false }] });
        const user = openSignedIn();
        const panel = await part("Email address");
        expect(await panel.findByText("Not confirmed")).toBeVisible();

        await user.click(panel.getByRole("button", { name: "Send the link again" }));

        expect(await panel.findByRole("status")).toHaveTextContent("We have sent the link to ada@example.com.");
        expect(api.calls()).toContain("POST /api/account/security/email/confirmation");
    });

    test("a link that is cut off says so", async () => {
        fakeApi();
        open("/confirm-email#userId=7");
        expect(await screen.findByText(/This link is not complete\./)).toBeVisible();
        expect(screen.queryByRole("button", { name: "Use this address" })).toBeNull();
    });
});

describe("two-step sign-in", () => {
    async function start(user: ReturnType<typeof userEvent.setup>) {
        const form = await part("Two-step sign-in");
        await user.type(await form.findByLabelText("Password"), "Passw0rd!");
        await user.click(form.getByRole("button", { name: "Set up" }));
        await form.findByLabelText("Code from the app");
        return form;
    }

    test("is set up with a picture or a key, and shows the recovery codes once", async () => {
        fakeApi();
        const copied = vi.fn(async () => {});
        const user = openSignedIn();
        vi.spyOn(navigator.clipboard, "writeText").mockImplementation(copied);
        const form = await start(user);

        expect(form.getByRole("img", { name: "QR code for your authenticator app" })).toBeVisible();
        expect(form.getByText("abcd efgh")).toBeVisible();
        await user.type(form.getByLabelText("Code from the app"), "123456");
        await user.click(form.getByRole("button", { name: "Turn on" }));

        expect(await form.findByText("AAAA-1111")).toBeVisible();
        expect(stored().accessToken).toBe("renewed-1");
        await user.click(form.getByRole("button", { name: "Copy codes" }));
        expect(copied).toHaveBeenCalledWith("AAAA-1111\nBBBB-2222");
        expect(await form.findByText("Copied.")).toBeVisible();
        await user.click(form.getByRole("button", { name: "I have saved them" }));

        expect(screen.queryByText("AAAA-1111")).toBeNull();
        expect(await form.findByText("On")).toBeVisible();
        expect(form.getByText("2 recovery codes left")).toBeVisible();
    });

    test("says so when copying is not allowed", async () => {
        fakeApi();
        const user = openSignedIn();
        vi.spyOn(navigator.clipboard, "writeText").mockRejectedValue(new Error("no"));
        const form = await start(user);
        await user.type(form.getByLabelText("Code from the app"), "123456");
        await user.click(form.getByRole("button", { name: "Turn on" }));
        await user.click(await form.findByRole("button", { name: "Copy codes" }));

        expect(await form.findByText("Copying did not work. Select the codes and copy them yourself.")).toBeVisible();
    });

    test("a wrong code changes nothing, and the next one can be tried", async () => {
        fakeApi();
        const user = openSignedIn();
        const form = await start(user);

        await user.type(form.getByLabelText("Code from the app"), "000000");
        await user.click(form.getByRole("button", { name: "Turn on" }));

        expect(await form.findByRole("alert")).toHaveTextContent("This code is not right.");
        expect(form.getByText("abcd efgh")).toBeVisible();
    });

    test("can get new recovery codes and be turned off, both with the password", async () => {
        const api = fakeApi();
        const user = openSignedIn();
        const form = await start(user);
        await user.type(form.getByLabelText("Code from the app"), "123456");
        await user.click(form.getByRole("button", { name: "Turn on" }));
        await user.click(await form.findByRole("button", { name: "I have saved them" }));

        await user.type(await form.findByLabelText("Password"), "Passw0rd!");
        await user.click(form.getByRole("button", { name: "New recovery codes" }));
        expect(await form.findByText("CCCC-3333")).toBeVisible();
        await user.click(form.getByRole("button", { name: "I have saved them" }));

        await user.type(await form.findByLabelText("Password"), "wrong");
        await user.click(form.getByRole("button", { name: "Turn off" }));
        expect(await form.findByRole("alert")).toHaveTextContent("Incorrect password.");
        await user.clear(form.getByLabelText("Password"));
        await user.type(form.getByLabelText("Password"), "Passw0rd!");
        await user.click(form.getByRole("button", { name: "Turn off" }));

        expect(await form.findByRole("button", { name: "Set up" })).toBeVisible();
        expect(stored().accessToken).toBe("renewed-2");
        expect(api.calls()).toContain("DELETE /api/account/security/two-factor");
    });
});

describe("personal data", () => {
    test("can be downloaded", async () => {
        fakeApi();
        const user = openSignedIn();
        const files: Blob[] = [];
        const urls = Object.assign(URL, { createObjectURL: (file: Blob) => { files.push(file); return "blob:data"; }, revokeObjectURL: vi.fn() });
        const names: string[] = [];
        vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) { names.push(this.download); });

        await user.click((await part("Your data")).getByRole("button", { name: "Download your data" }));

        await waitFor(() => expect(names).toEqual(["personal-data.json"]));
        expect(JSON.parse(await files[0]!.text())).toEqual({ Email: "ada@example.com" });
        await waitFor(() => expect(urls.revokeObjectURL).toHaveBeenCalledWith("blob:data"));
    });

    test("the account is deleted only with the password", async () => {
        const api = fakeApi();
        localStorage.setItem("cart", "cart-1");
        const user = openSignedIn();
        await user.click((await part("Your data")).getByRole("button", { name: "Delete account" }));
        const dialog = within(await screen.findByRole("dialog", { name: "Delete your account?" }));

        await user.type(dialog.getByLabelText("Password"), "wrong");
        await user.click(dialog.getByRole("button", { name: "Delete account" }));
        expect(await dialog.findByRole("alert")).toHaveTextContent("Incorrect password.");
        expect(sessionStorage.getItem("session")).not.toBeNull();
        await user.clear(dialog.getByLabelText("Password"));
        await user.type(dialog.getByLabelText("Password"), "Passw0rd!");
        await user.click(dialog.getByRole("button", { name: "Delete account" }));

        expect(await screen.findByText("Your account is deleted.")).toBeVisible();
        expect(sessionStorage.getItem("session")).toBeNull();
        expect(localStorage.getItem("cart")).toBeNull();
        expect(api.calls().filter(c => c === "DELETE /api/account/security")).toHaveLength(2);
    });
});

describe("the management area", () => {
    test("stays closed while an owner needs two-step sign-in", async () => {
        const api = fakeManageApi({ required: { twoFactor: false } });
        openAsOwner("/manage/orders");

        expect(await screen.findByRole("heading", { name: "Turn on two-step sign-in first" })).toBeVisible();
        expect(screen.getByRole("link", { name: "Turn it on" })).toHaveAttribute("href", "/account/security");
        expect(screen.queryByRole("navigation", { name: "Manage shop" })).toBeNull();
        expect(api.calls().filter(c => c.includes("/manage/"))).toEqual([]);
    });

    test("opens once it is on", async () => {
        fakeManageApi({ required: { twoFactor: true } });
        openAsOwner("/manage/orders");
        expect(await screen.findByRole("heading", { name: "Orders" })).toBeVisible();
    });


    test("tells an owner without two-step sign-in to turn it on", async () => {
        fakeManageApi();
        openAsOwner("/manage");

        expect(await screen.findByRole("link", { name: "Turn on two-step sign-in" })).toHaveAttribute("href", "/account/security");
    });
});
