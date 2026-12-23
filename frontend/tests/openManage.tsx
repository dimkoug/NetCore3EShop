import { render } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { createMemoryRouter, RouterProvider } from "react-router";
import { routes } from "../src/routes";
import { rememberOwner } from "./fakeManageApi";

export function open(address: string) {
    const router = createMemoryRouter(routes, { initialEntries: [address] });
    render(<RouterProvider router={router} />);
    return { user: userEvent.setup(), address: () => router.state.location.pathname + router.state.location.search, router };
}

export function openAsOwner(address: string) {
    rememberOwner();
    return open(address);
}
