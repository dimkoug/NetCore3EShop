import type { RouteObject } from "react-router";
import { App } from "./App";
import { LoadError } from "./components/LoadError";

/**
 * The addresses themselves are in App. This one is for the router, which can only ask before somebody leaves a changed form
 * if it knows its routes. The error page also helps when the management area has moved with a new version of the shop.
 */
export const routes: RouteObject[] = [
    { path: "*", element: <App />, errorElement: <LoadError retry={() => window.location.reload()} /> },
];
