import { Button } from "../ui/Button";
import { PageHeader } from "../ui/PageHeader";
import { Page } from "./Page";

export function LoadError({ retry }: { retry: () => void }) {
    return (
        <Page narrow>
            <div role="alert">
                <PageHeader title="This page could not be loaded" />
                <p className="mb-6">The shop did not answer as expected. Your cart is safe.</p>
                <Button type="button" variant="primary" onClick={retry}>Try again</Button>
            </div>
        </Page>
    );
}
