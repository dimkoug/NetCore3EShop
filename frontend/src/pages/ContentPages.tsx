import type { ReactNode } from "react";
import { Link, useSearchParams } from "react-router";
import {
    useApi, type BlogCategory, type ContentDetails, type ContentList, type ContentSummary, type EventDetails, type EventSummary,
    type EventTimes, type PublicOffer,
} from "../api";
import { day, moment, period } from "../components/dates";
import { LoadError } from "../components/LoadError";
import { Page } from "../components/Page";
import { Badge } from "../ui/Badge";
import { ButtonLink, TextLink } from "../ui/Button";
import { EmptyState } from "../ui/EmptyState";
import { PageHeader } from "../ui/PageHeader";
import { Pager } from "../ui/Pager";
import { Panel } from "../ui/Panel";
import { NotFoundPage } from "./NotFoundPage";

export function BlogPage() {
    const [params] = useSearchParams();
    const category = params.get("category");
    if (category !== null && !/^\d{1,9}$/.test(category)) return <NotFoundPage />;
    return (
        <List<ContentSummary> title="Blog" path="/blog" at="/blog" nothing="blog posts" filter={category ? { categoryId: category } : {}}
            above={<BlogCategories chosen={category} />} about={post => day(post.date)} />
    );
}

function BlogCategories({ chosen }: { chosen: string | null }) {
    // Without them the posts are still there, so a failure is not worth a message.
    const { data } = useApi<BlogCategory[]>("/blog/categories");
    if (!data?.length) return null;
    const link = (id: string | null, title: string) => (
        <li key={id}>
            <Link to={id ? `/blog?category=${id}` : "/blog"} aria-current={id === chosen ? "page" : undefined}
                className="flex min-h-11 items-center font-medium wrap-anywhere text-link underline-offset-4 hover:underline aria-[current=page]:font-bold aria-[current=page]:text-ink aria-[current=page]:underline">{title}</Link>
        </li>
    );
    return (
        <nav aria-label="Blog categories" className="mb-2">
            <ul className="flex flex-wrap gap-x-5.5">{link(null, "All posts")}{data.map(({ id, title }) => link(String(id), title))}</ul>
        </nav>
    );
}

export function BlogPostPage({ id }: { id: number }) {
    return <Details<ContentDetails> path={`/blog/${id}`} back={<TextLink alone to="/blog">All blog posts</TextLink>} about={post => day(post.date)} />;
}

export function PressPage() {
    return <List<ContentSummary> title="Press releases" path="/press-releases" at="/press" nothing="press releases" about={release => day(release.date)} />;
}

export function PressReleasePage({ id }: { id: number }) {
    return (
        <Details<ContentDetails> path={`/press-releases/${id}`} back={<TextLink alone to="/press">All press releases</TextLink>}
            about={release => day(release.date)} />
    );
}

export function EventsPage() {
    return <List<EventSummary> title="Events" path="/events" at="/events" nothing="events" about={event => <WhenAndWhere event={event} />} />;
}

export function EventPage({ id }: { id: number }) {
    return <Details<EventDetails> path={`/events/${id}`} back={<TextLink alone to="/events">All events</TextLink>} about={event => <WhenAndWhere event={event} />} />;
}

function WhenAndWhere({ event: { start, end, location, over } }: { event: EventTimes }) {
    return (
        <span className="flex flex-wrap items-center gap-x-4 gap-y-1">
            <span>{period(start, end)}</span>
            {location && <span className="wrap-anywhere">{location}</span>}
            {over && <Badge tone="neutral">Over</Badge>}
        </span>
    );
}

export function OffersPage() {
    const { data, error, retry } = useApi<PublicOffer[]>("/offers");
    if (error) return <LoadError retry={retry} />;
    return (
        <Page>
            <title>Offers - Asp Core E-shop</title>
            <PageHeader title="Offers" actions={<ButtonLink to="/products">Browse products</ButtonLink>} />
            {data?.length === 0 && <Nothing of="offers" />}
            {!!data?.length && (
                <ul className="grid gap-2.5 sm:grid-cols-2 sm:gap-4.5 xl:grid-cols-3">
                    {data.map(({ id, title, description, end }) => (
                        <li key={id} className="grid">
                            <Panel title={title}>
                                <p className="wrap-break-word whitespace-pre-line">{description}</p>
                                <p className="mt-3 text-muted">{`Until ${moment(end)}`}</p>
                            </Panel>
                        </li>
                    ))}
                </ul>
            )}
        </Page>
    );
}

const Nothing = ({ of }: { of: string }) => <EmptyState title={`There are no ${of} at the moment.`} />;

interface Item { id: number; title: string; excerpt: string; picture: string | null }
interface ListProps<T> {
    title: string; nothing: string;
    /** In the API, and that of the pages in the shop. */
    path: string; at: string;
    filter?: Record<string, string>; above?: ReactNode; about: (item: T) => ReactNode;
}

function List<T extends Item>({ title, nothing, path, at, filter = {}, above, about }: ListProps<T>) {
    const [params] = useSearchParams();
    const page = params.get("page") ?? "";
    const query = String(new URLSearchParams(/^\d{1,9}$/.test(page) ? { ...filter, page } : filter));
    const { data, error, retry } = useApi<ContentList<T>>(query ? `${path}?${query}` : path);
    if (error?.status === 404) return <NotFoundPage />;
    if (error) return <LoadError retry={retry} />;
    return (
        <Page>
            <title>{`${title} - Asp Core E-shop`}</title>
            <PageHeader title={title} />
            {above}
            {data?.totalCount === 0 && <Nothing of={nothing} />}
            {!!data?.items.length && (
                <Panel>
                    <ul className="divide-y divide-line">
                        {data.items.map(item => (
                            <li key={item.id} className="flex gap-4 py-4 first:pt-0 last:pb-0 sm:gap-6">
                                {item.picture && (
                                    <img src={item.picture} alt="" loading="lazy" className="size-20 shrink-0 rounded-sm bg-picture object-contain p-1 sm:size-32" />
                                )}
                                <div className="min-w-0 flex-1">
                                    <h2 className="wrap-anywhere"><Link to={`${at}/${item.id}`} className="underline-offset-4 hover:text-link hover:underline">{item.title}</Link></h2>
                                    <div className="mt-1 text-sm text-muted">{about(item)}</div>
                                    <p className="mt-2 max-w-prose wrap-anywhere">{item.excerpt}</p>
                                </div>
                            </li>
                        ))}
                    </ul>
                </Panel>
            )}
            {!!data?.totalCount && <Pager page={data.page} totalPages={data.totalPages} />}
        </Page>
    );
}

function Details<T extends { title: string; text: string; pictures: string[] }>({ path, back, about }: {
    path: string; back: ReactNode; about: (item: T) => ReactNode;
}) {
    const { data, error, retry } = useApi<T>(path);
    if (error?.status === 404) return <NotFoundPage />;
    if (error) return <LoadError retry={retry} />;
    if (!data) return <Page white>{null}</Page>;
    return (
        <Page white>
            <title>{`${data.title} - Asp Core E-shop`}</title>
            <p className="mb-3 text-sm">{back}</p>
            <article className="max-w-prose">
                <h1>{data.title}</h1>
                <div className="mt-1.5 text-muted">{about(data)}</div>
                {data.pictures.map(picture => (
                    <img key={picture} src={picture} alt="" className="mt-4 max-h-120 w-full rounded-md bg-picture object-contain p-2" />
                ))}
                <p className="mt-4 text-base wrap-anywhere whitespace-pre-line">{data.text}</p>
            </article>
        </Page>
    );
}
