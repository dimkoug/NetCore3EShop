import { render } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { createMemoryRouter, RouterProvider, type Location } from "react-router";
import { routes } from "../src/routes";
import { rememberOwner } from "./fakeManageApi";

/** `address` can also be a place in the history, which the browser keeps when the page is loaded again. */
export function open(address: string | Location) {
    const router = createMemoryRouter(routes, { initialEntries: [address] });
    render(<RouterProvider router={router} />);
    return { user: userEvent.setup(), address: () => router.state.location.pathname + router.state.location.search, router };
}

export function openAsOwner(address: string | Location) {
    rememberOwner();
    return open(address);
}
