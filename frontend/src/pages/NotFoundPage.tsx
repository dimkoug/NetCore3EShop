import { Page } from "../components/Page";
import { ButtonLink } from "../ui/Button";
import { PageHeader } from "../ui/PageHeader";

export function NotFoundPage() {
    return (
        <Page narrow>
            <title>Page not found - Asp Core E-shop</title>
            <PageHeader title="Page not found" />
            <p className="mb-6">The address may be mistyped, or the product is no longer sold.</p>
            <ButtonLink to="/products" variant="primary">Browse products</ButtonLink>
        </Page>
    );
}
