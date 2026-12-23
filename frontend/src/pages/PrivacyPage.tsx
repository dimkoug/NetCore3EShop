import { Page } from "../components/Page";
import { PageHeader } from "../ui/PageHeader";

/** Only the owner can say what happens with the data of customers. The text has to be written before the shop opens, see TODO.md. */
export function PrivacyPage() {
    return (
        <Page narrow>
            <title>Privacy policy - Asp Core E-shop</title>
            <PageHeader title="Privacy policy" />
            <p>This shop has not published its privacy policy yet.</p>
        </Page>
    );
}
