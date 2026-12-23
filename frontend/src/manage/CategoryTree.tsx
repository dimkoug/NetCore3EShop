import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { useNavigate } from "react-router";
import Sortable, { type SortableEvent } from "sortablejs";
import { messageOf } from "../shop";
import { Button, ButtonLink, TextLink } from "../ui/Button";
import { DownIcon, GripIcon, UpIcon } from "../ui/icons";
import { PageHeader } from "../ui/PageHeader";
import { Panel } from "../ui/Panel";
import { DeleteDialog } from "./DeleteDialog";
import { NotLoaded, State } from "./ListPage";
import { useManage, useManageApi } from "./manageApi";
import type { Section } from "./sections";

interface Node { id: number; title: string; published: boolean; deleted: boolean; children: Node[] }

/** The categories directly below `parent`, or those at the top. */
const below = (tree: Node[], parent: number | null): Node[] | undefined =>
    parent === null ? tree : find(tree, parent)?.children;

function find(tree: Node[], id: number): Node | undefined {
    for (const node of tree) {
        const found = node.id === id ? node : find(node.children, id);
        if (found) return found;
    }
}

const replace = (tree: Node[], parent: number | null, children: Node[]): Node[] => parent === null
    ? children
    : tree.map(node => ({ ...node, children: node.id === parent ? children : replace(node.children, parent, children) }));

const without = (tree: Node[], id: number): Node[] =>
    tree.filter(node => node.id !== id).map(node => ({ ...node, children: without(node.children, id) }));

/** Of both shops. Every change is shown at once and saved; if the server refuses it, the category goes back. */
export function CategoryTree({ section }: { section: Section }) {
    const { send } = useManage();
    const navigate = useNavigate();
    const { data, error, retry } = useManageApi<Node[]>("/shop-categories/tree");
    const [tree, setTree] = useState(data);
    const [saving, setSaving] = useState(false);
    const [message, setMessage] = useState<{ text: string; failed?: boolean }>({ text: "" });
    const [deleting, setDeleting] = useState<Node>();
    const root = useRef<HTMLDivElement>(null);
    const focus = useRef<{ id: number; way: "up" | "down" } | null>(null);
    useEffect(() => {
        setTree(data);
        setMessage({ text: "" });
    }, [data]);

    // Moving an element in the page takes the focus away. At the end of a list only the other button is left.
    useLayoutEffect(() => {
        if (!focus.current) return;
        const { id, way } = focus.current;
        focus.current = null;
        const button = (name: string) => root.current?.querySelector<HTMLButtonElement>(`[data-move="${name} ${id}"]:not(:disabled)`);
        (button(way) ?? button(way === "up" ? "down" : "up"))?.focus();
    }, [tree]);

    /** `way` is for the button that was pressed, which keeps the focus. */
    async function move(id: number, parentId: number | null, index: number, way?: "up" | "down") {
        if (saving || !tree) return;
        const node = find(tree, id)!, rest = without(tree, id);
        const siblings = below(rest, parentId);
        if (!siblings) return;
        const after = siblings.toSpliced(index, 0, node), before = tree;
        if (after.map(n => n.id).join() === below(tree, parentId)!.map(n => n.id).join()) return;

        if (way) focus.current = { id, way };
        setTree(replace(rest, parentId, after));
        setSaving(true);
        setMessage({ text: "Saving…" });
        try {
            await send(`/shop-categories/${id}/move`, { method: "POST", body: { parentId, siblings: after.map(n => n.id) } });
            setMessage({ text: `${node.title} is moved.` });
        } catch (e) {
            // Not if the owner has gone on to something else.
            if (way && document.activeElement?.matches(`[data-move$=" ${id}"]`)) focus.current = { id, way };
            setTree(before);
            setMessage({ text: messageOf(e), failed: true });
        } finally {
            setSaving(false);
        }
    }

    const step = (id: number, parent: number | null, index: number, way: "up" | "down") =>
        void move(id, parent, index + (way === "up" ? -1 : 1), way);
    // The lists of SortableJS live longer than one rendering.
    const drop = useRef(move);
    useEffect(() => { drop.current = move; });

    return <>
        <title>{`${section.title} - Manage Asp Core E-shop`}</title>
        <PageHeader title={section.title} actions={<ButtonLink variant="primary" to={`/manage/${section.path}/new`}>Add {section.singular}</ButtonLink>} />
        {error ? <NotLoaded error={error} retry={retry} /> : (
            <Panel>
                <p className="max-w-prose text-muted">
                    Drag a category by its handle, or use the arrows, to change its place. Every change is saved at once. Products go only in
                    categories without others below them.
                </p>
                {/* Always as high as one line, so that the tree does not jump when a message appears. */}
                <div className="my-2 flex min-h-control flex-wrap items-center gap-x-3">
                    <p role="status" className={message.failed ? "font-semibold text-bad" : "text-muted"}>{message.text}</p>
                    {message.failed && <Button type="button" onClick={retry}>Load again</Button>}
                </div>
                <div ref={root} className="group/tree">
                    {tree && (
                        <Branch nodes={tree} parent={null} title="top level" saving={saving} onStep={step} onDelete={setDeleting}
                            onDrag={dragging => root.current?.toggleAttribute("data-dragging", dragging)}
                            onDrop={(id, parent, index) => void drop.current(id, parent, index)} />
                    )}
                </div>
            </Panel>
        )}
        {deleting && (
            <DeleteDialog section={section} item={{ ...deleting }} onClose={() => setDeleting(undefined)} onDeleted={done => {
                setDeleting(undefined);
                retry();
                navigate("", { replace: true, state: { done } });
            }} />
        )}
    </>;
}

interface BranchProps {
    nodes: Node[]; parent: number | null; title: string; saving: boolean;
    onStep: (id: number, parent: number | null, index: number, way: "up" | "down") => void;
    onDelete: (node: Node) => void;
    onDrag: (dragging: boolean) => void;
    onDrop: (id: number, parent: number | null, index: number) => void;
}

function Branch({ nodes, parent, title, ...shared }: BranchProps) {
    const { saving, onStep, onDelete, onDrag, onDrop } = shared;
    const list = useRef<HTMLUListElement>(null);
    const sortable = useRef<Sortable>(null);
    const handlers = useRef({ onDrag, onDrop });
    useEffect(() => { handlers.current = { onDrag, onDrop }; });

    useEffect(() => {
        const created = new Sortable(list.current!, {
            group: "categories", handle: "[data-handle]", animation: 150, fallbackOnBody: true, invertSwap: true, emptyInsertThreshold: 12,
            onStart: () => handlers.current.onDrag(true),
            onEnd: ({ item, from, to, oldIndex, newIndex }: SortableEvent) => {
                handlers.current.onDrag(false);
                // React has to find the elements where it put them. It moves them itself when the tree changes.
                item.remove();
                from.insertBefore(item, from.children[oldIndex!] ?? null);
                const target = to.dataset.parent;
                handlers.current.onDrop(Number(item.dataset.id), target ? Number(target) : null, newIndex!);
            },
        });
        sortable.current = created;
        return () => created.destroy();
    }, []);
    useEffect(() => { sortable.current!.option("disabled", saving); }, [saving]);

    // A branch without categories is always as high, so that nothing jumps when a drag starts, but only visible then.
    const look = parent === null ? "" : "ml-3 border-l-2 pl-3 sm:ml-5 sm:pl-5";
    const empty = nodes.length === 0 ? "mb-1.5 min-h-3.5 rounded-sm border-transparent group-data-dragging/tree:border-action group-data-dragging/tree:bg-quiet" : "border-line";
    return (
        <ul ref={list} data-parent={parent ?? ""} aria-label={`Categories: ${title}`} className={`${look} ${empty}`}>
            {nodes.map((node, i) => (
                <li key={node.id} data-id={node.id} className="[&.sortable-ghost>div]:border-dashed [&.sortable-ghost>div]:border-action [&.sortable-ghost>div]:bg-quiet">
                    <div className="mb-1.5 flex flex-wrap items-center gap-x-2 rounded-md border border-line bg-panel py-0.5 pr-1">
                        <span data-handle title="Drag to move" className="grid min-h-control w-9 cursor-grab touch-none place-items-center text-muted"><GripIcon className="size-5" /></span>
                        <TextLink alone to={`/manage/shop-categories/${node.id}`}>{node.title}</TextLink>
                        {(node.deleted || !node.published) && <State published={node.published} deleted={node.deleted} />}
                        <span className="ml-auto flex flex-wrap items-center">
                            <Button type="button" variant="quiet" aria-label={`Move ${node.title} up`} data-move={`up ${node.id}`} busy={saving} disabled={i === 0}
                                onClick={() => onStep(node.id, parent, i, "up")}><UpIcon className="size-5" /></Button>
                            <Button type="button" variant="quiet" aria-label={`Move ${node.title} down`} data-move={`down ${node.id}`} busy={saving} disabled={i === nodes.length - 1}
                                onClick={() => onStep(node.id, parent, i, "down")}><DownIcon className="size-5" /></Button>
                            <ButtonLink variant="quiet" to={`/manage/shop-categories/new?parentId=${node.id}`} aria-label={`Add a category below ${node.title}`}>Add below</ButtonLink>
                            <Button type="button" variant="quiet" aria-label={`Delete ${node.title}`} onClick={() => onDelete(node)}>Delete</Button>
                        </span>
                    </div>
                    <Branch nodes={node.children} parent={node.id} title={node.title} {...shared} />
                </li>
            ))}
        </ul>
    );
}
