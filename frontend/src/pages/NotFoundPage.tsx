import { Link } from "react-router";

export function NotFoundPage() {
    return (
        <div className="mx-auto max-w-md py-12 text-center">
            <title>Page not found - Asp Core E-shop</title>
            <h1>Page not found</h1>
            <p className="my-6">The address may be mistyped, or the product is no longer sold.</p>
            <Link to="/" className="button-primary">Browse products</Link>
        </div>
    );
}
