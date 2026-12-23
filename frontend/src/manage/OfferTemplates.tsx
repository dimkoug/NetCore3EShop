// Every kind of offer by the name owners know it by. The list comes from the API, which also knows the time of the shop.
import { useSearchParams } from "react-router";
import { ButtonLink, TextLink } from "../ui/Button";
import { PageHeader } from "../ui/PageHeader";
import { Panel } from "../ui/Panel";
import { ListPage, NotLoaded } from "./ListPage";
import { useManageApi } from "./manageApi";
import type { Section } from "./sections";

interface Template { title: string; example: string; toDo: string | null; values: Record<string, string> }
interface Group { title: string; templates: Template[] }

const useTemplates = (wanted: boolean) => useManageApi<Group[]>(wanted ? "/offers/templates" : null);

export function OfferList({ section }: { section: Section }) {
    return (
        <ListPage section={section}>
            <p className="mb-4">Not sure where to start? <TextLink to="/manage/offers/templates">Choose one of the ready-made offers</TextLink>.</p>
        </ListPage>
    );
}

export function OfferTemplates() {
    const { data, error, retry } = useTemplates(true);
    return <>
        <title>Ready-made offers - Manage Asp Core E-shop</title>
        <PageHeader title="Ready-made offers" />
        <p className="mb-4 max-w-3xl">Choose one to open a form that is already filled in. Any kind of offer can be combined with any way to activate it.</p>
        {error && error.status !== 401 && <NotLoaded error={error} retry={retry} />}
        <div className="grid items-start gap-4 lg:grid-cols-2">
            {data?.map(({ title, templates }) => (
                <Panel key={title} title={title}>
                    <ul className="divide-y divide-line">
                        {templates.map(template => (
                            <li key={template.title} className="flex items-center justify-between gap-4 py-2">
                                <div className="min-w-0 wrap-anywhere"><strong>{template.title}</strong><br />{template.example}</div>
                                <ButtonLink variant="quiet" aria-label={`Use ${template.title}`}
                                    to={`/manage/offers/new?${new URLSearchParams({ ...template.values, template: template.title })}`}>Use</ButtonLink>
                            </li>
                        ))}
                    </ul>
                </Panel>
            ))}
        </div>
    </>;
}

/** Above a form that was filled in by a ready-made offer: what the owner still has to choose. */
export function OfferToDo() {
    const name = useSearchParams()[0].get("template");
    const { data, error, retry } = useTemplates(name !== null);
    if (error && error.status !== 401) return <div className="mb-4 max-w-3xl"><NotLoaded error={error} retry={retry} /></div>;
    const toDo = data?.flatMap(g => g.templates).find(t => t.title === name)?.toDo;
    return toDo && <p className="mb-4 max-w-3xl rounded-md bg-quiet px-4 py-2.5 font-semibold">{toDo}</p>;
}
