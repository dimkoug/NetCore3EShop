import { useState, type FormEvent, type ReactNode } from "react";
import { useLocation, useNavigate, useSearchParams } from "react-router";
import type { ApiError } from "../api";
import { Badge } from "../ui/Badge";
import { Button, ButtonLink, TextLink } from "../ui/Button";
import { EmptyState } from "../ui/EmptyState";
import { PageHeader } from "../ui/PageHeader";
import { Pager } from "../ui/Pager";
import { Panel } from "../ui/Panel";
import { Table, type Column } from "../ui/Table";
import { DeleteDialog } from "./DeleteDialog";
import { pictureAddress, useManage, useManageApi, type Item, type ItemList } from "./manageApi";
import { kindOf, nameOf, textOf, type Section } from "./sections";

/** The items of a section, page by page. Page and search are in the address. `children` come above the list. */
export function ListPage({ section, children }: { section: Section; children?: ReactNode }) {
    const [params] = useSearchParams();
    const { search } = useLocation();
    const navigate = useNavigate();
    const asked = Number(params.get("page")), q = section.search ? params.get("q") ?? "" : "";
    const query = new URLSearchParams();
    if (Number.isInteger(asked) && asked > 1) query.set("page", String(asked));
    if (q) query.set("q", q);
    const { data, error, loading, retry } = useManageApi<ItemList>(`/${section.path}${query.size ? `?${query}` : ""}`);
    const [deleting, setDeleting] = useState<Item>();

    const columns = section.columns.map(({ name, label }, i): Column<Item> => {
        const kind = kindOf(section, name);
        const show = (item: Item): ReactNode => kind === "picture" && item[name]
            ? <img src={pictureAddress(String(item[name]))} alt="" loading="lazy" className="inline-block size-10 rounded-sm bg-picture object-contain" />
            : textOf(section, name, item);
        if (i > 0) return { title: label, cell: show, nowrap: kind === "datetime", numeric: kind === "money" || kind === "number" };
        return {
            title: label,
            cell: item => (
                // The form leads back to this page of the list.
                <TextLink alone to={`/manage/${section.path}/${item.id}`} state={{ list: search }}>
                    {kind === "picture" && <>{show(item)} </>}{nameOf(section, item)}
                </TextLink>
            ),
        };
    });
    if (section.fields.some(f => f.name === "published")) columns.push({ title: "State", nowrap: true, cell: item => <State published={item.published} deleted={item.deleted} /> });
    if (section.canAdd !== false) columns.push({
        title: "Actions", nowrap: true,
        cell: item => <Button type="button" variant="quiet" aria-label={`Delete ${nameOf(section, item)}`} onClick={() => setDeleting(item)}>Delete</Button>,
    });

    const add = section.canAdd !== false && <ButtonLink variant="primary" to={`/manage/${section.path}/new`}>Add {section.singular}</ButtonLink>;
    return <>
        <title>{`${section.title} - Manage Asp Core E-shop`}</title>
        <PageHeader title={section.title} actions={add} />
        {children}
        {error ? <NotLoaded error={error} retry={retry} /> : (
            <div aria-busy={loading}>
                {section.search && <Search key={q} text={q} section={section} />}
                {data && (data.totalCount === 0
                    ? <EmptyState title={q ? "Nothing found" : `No ${section.title.toLowerCase()} yet`} action={!q && add} />
                    : (
                        <Panel>
                            {data.items.length > 0 && <Table caption={section.title} columns={columns} rows={data.items} rowKey={item => item.id} />}
                            <Pager page={data.page} totalPages={data.totalPages} />
                        </Panel>
                    ))}
            </div>
        )}
        {deleting && (
            <DeleteDialog section={section} item={deleting} onClose={() => setDeleting(undefined)} onDeleted={done => {
                setDeleting(undefined);
                retry();
                navigate(search, { replace: true, state: { done } });
            }} />
        )}
    </>;
}

/** What the public sees of it. */
export function State({ published, deleted }: { published: unknown; deleted: unknown }) {
    if (deleted) return <Badge tone="bad">Deleted</Badge>;
    return published ? <Badge tone="good">Published</Badge> : <Badge>Hidden</Badge>;
}

function Search({ text, section }: { text: string; section: Section }) {
    const navigate = useNavigate();
    function search(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const q = String(new FormData(event.currentTarget).get("q")).trim();
        navigate(q ? `?${new URLSearchParams({ q })}` : "?");
    }
    return (
        <form role="search" onSubmit={search} className="mb-3 flex max-w-md gap-2">
            <input name="q" type="search" defaultValue={text} aria-label={`Search ${section.title.toLowerCase()}`} placeholder={`Search by ${section.search}`}
                className="min-h-control min-w-0 flex-1 rounded-md border border-control bg-panel px-3 placeholder:text-muted" />
            <Button>Search</Button>
        </form>
    );
}

/** Instead of what could not be loaded. After signing in it loads by itself. */
export function NotLoaded({ error, retry }: { error: ApiError; retry: () => void }) {
    const { askToSignIn } = useManage();
    // No alert: the dialog has already said it.
    if (error.status === 401) return (
        <Panel>
            <p className="mb-3 font-semibold">Your sign-in has ended. Sign in to see this.</p>
            <Button type="button" onClick={askToSignIn}>Sign in</Button>
        </Panel>
    );
    return (
        <div role="alert">
            <Panel>
                <p className="mb-3 font-semibold">This could not be loaded. {error.message}</p>
                <Button type="button" onClick={retry}>Try again</Button>
            </Panel>
        </div>
    );
}
