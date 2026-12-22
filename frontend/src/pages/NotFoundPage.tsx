import { ButtonLink } from "../ui/Button";
import { PageHeader } from "../ui/PageHeader";

export function NotFoundPage() {
    return (
        <>
            <title>Page not found - Asp Core E-shop</title>
            <PageHeader title="Page not found" />
            <p className="mb-6">The address may be mistyped, or the product is no longer sold.</p>
            <ButtonLink to="/" variant="primary">Browse products</ButtonLink>
        </>
    );
}
