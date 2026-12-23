import { useEffect, useId, useRef, useState, type ComponentType, type ReactNode, type SubmitEvent } from "react";
import { useLocation, useNavigate, useSearchParams } from "react-router";
import { ApiError } from "../api";
import { messageOf } from "../shop";
import { Button, TextLink } from "../ui/Button";
import { FormError } from "../ui/Field";
import { PageHeader } from "../ui/PageHeader";
import { Panel } from "../ui/Panel";
import { DeleteDialog } from "./DeleteDialog";
import { emptyValue, FieldInput, valueFromAddress, valueToSend, type Field, type Values } from "./fields";
import { NotLoaded } from "./ListPage";
import { useManage, useManageApi, type Item } from "./manageApi";
import { nameOf, type Section } from "./sections";

/** Above a form, without the item for something new. */
export type Intro = ComponentType<{ item?: Item }>;
/** Below the form of an item that is already saved. */
export type Extras = ComponentType<{ id: number; item: Item }>;

/** Something new. The address can fill in fields: `?title=Fair`. */
export function NewPage({ section, Intro }: { section: Section; Intro?: Intro }) {
    const [params] = useSearchParams();
    const [start] = useState(() => {
        const defaults = typeof section.defaults === "function" ? section.defaults() : section.defaults;
        return Object.fromEntries(section.fields.map(field =>
            [field.name, params.has(field.name) ? valueFromAddress(field, params) : defaults?.[field.name] ?? emptyValue(field)]));
    });
    return <Form section={section} title={`New ${section.singular}`} start={start} intro={Intro && <Intro />} />;
}

export function EditPage({ section, id, Intro, Extras }: { section: Section; id: number; Intro?: Intro; Extras?: Extras }) {
    const { data: item, error, retry } = useManageApi<Item>(`/${section.path}/${id}`);
    const title = `Edit ${section.singular}`;
    if (item) return <>
        <Form section={section} title={title} item={item} start={Object.fromEntries(section.fields.map(f => [f.name, item[f.name] ?? emptyValue(f)]))}
            intro={Intro && <Intro item={item} />} />
        {Extras && <Extras id={id} item={item} />}
    </>;
    return <>
        <PageHeader title={title} />
        {error?.status === 404
            ? <Panel><p>This {section.singular} no longer exists. <TextLink to={`/manage/${section.path}`}>See all {section.title.toLowerCase()}</TextLink></p></Panel>
            : error && error.status !== 401 && <NotLoaded error={error} retry={retry} />}
    </>;
}

function Form({ section, title, item, start, intro }: { section: Section; title: string; item?: Item; start: Values; intro?: ReactNode }) {
    const { send, setUnsaved } = useManage();
    const navigate = useNavigate();
    const from = useLocation().state as { list?: string } | null;
    const list = `/manage/${section.path}${from?.list ?? ""}`;
    const [first] = useState(start);
    const [values, setValues] = useState(first);
    const [error, setError] = useState<ApiError | string>("");
    const [busy, setBusy] = useState(false);
    const sending = useRef(false);
    const [uploads, setUploads] = useState(0);
    const [deleting, setDeleting] = useState(false);

    const visible = section.fields.filter(field => field.showWhen?.(values) ?? true)
        .map(field => field.requiredWhen ? { ...field, required: field.requiredWhen(values) } : field);
    const parts: Field[][] = [];
    for (const field of visible) {
        const last = parts.at(-1);
        if (last && last[0]!.part === field.part) last.push(field);
        else parts.push([field]);
    }
    const toSend = (from: Values) => Object.fromEntries(section.fields.map(field => [field.name, valueToSend(field, from[field.name])]));
    const unsaved = uploads > 0 || JSON.stringify(toSend(values)) !== JSON.stringify(toSend(first));
    useEffect(() => setUnsaved(unsaved), [unsaved, setUnsaved]);
    useEffect(() => () => setUnsaved(false), [setUnsaved]);

    // What is about a field is shown there, the rest above the buttons.
    const byField = error instanceof ApiError ? error.fields : {};
    const others = Object.entries(byField).filter(([name]) => !visible.some(f => f.name === name)).map(([, text]) => text);
    const message = Object.keys(byField).length ? others.join(" ") || "Check the marked fields." : error && messageOfForm(error);

    function done(address: string, text: string, replace = false) {
        setUnsaved(false);
        navigate(address, { replace, state: { done: text, list: from?.list } });
    }

    async function save(event: SubmitEvent<HTMLFormElement>) {
        event.preventDefault();
        if (sending.current || uploads > 0) return;
        const next = (event.nativeEvent.submitter as HTMLButtonElement | null)?.value;
        // With what the form does not show, or saving would take it away.
        const body: Values = { ...item, ...toSend(values) };
        // To the API null means that the form says nothing about the picture, and an empty text takes it away.
        for (const { kind, name } of section.fields) if (kind === "picture" && item?.[name] && !body[name]) body[name] = "";
        for (const field of section.fields) if (!visible.some(f => f.name === field.name)) delete body[field.name];

        sending.current = true;
        setBusy(true);
        setError("");
        try {
            const id = item
                ? (await send(`/${section.path}/${item.id}`, { method: "PUT", body }), item.id)
                : (await send<{ id: number }>(`/${section.path}`, { method: "POST", body })).id;
            const text = `“${nameOf(section, { ...body, id })}” is saved.`;
            if (next === "stay") done(`/manage/${section.path}/${id}`, text, true);
            else if (next === "new") done(`/manage/${section.path}/new`, text, !item);
            else done(list, text);
        } catch (e) {
            setError(e instanceof ApiError ? e : messageOf(e));
            // Only here: after a success this form is still on the page for a moment, and must not save again.
            sending.current = false;
            setBusy(false);
        }
    }

    return <>
        <title>{`${title} - Manage Asp Core E-shop`}</title>
        <PageHeader title={title} />
        {intro}
        <Panel className="max-w-3xl">
            <form onSubmit={save} className="@container space-y-7">
                {parts.map(fields => (
                    <Part key={fields[0]!.part?.title ?? fields[0]!.name} part={fields[0]!.part}>
                        <div className="grid items-start gap-x-5 gap-y-4 @min-[36rem]:grid-cols-2">
                            {fields.map(field => (
                                <div key={field.name} className={`min-w-0 ${wide.includes(field.kind) ? "@min-[36rem]:col-span-2" : field.name === "published" ? "@min-[36rem]:col-start-1" : ""}`}>
                                    <FieldInput field={field} value={values[field.name]} error={byField[field.name]}
                                        self={item && { section: section.path, id: item.id }}
                                        onChange={value => setValues(all => ({ ...all, [field.name]: value }))}
                                        onBusy={started => setUploads(n => n + (started ? 1 : -1))} />
                                </div>
                            ))}
                        </div>
                    </Part>
                ))}
                {/* Beside the buttons, because the top of a long form is out of sight. */}
                <div className="space-y-4">
                    <FormError message={message} />
                    <div className="flex flex-wrap gap-3">
                        <Button variant="primary" busy={busy || uploads > 0}>Save</Button>
                        <Button value="stay" busy={busy || uploads > 0}>Save and keep editing</Button>
                        {section.canAdd !== false && <Button value="new" busy={busy || uploads > 0}>Save and add another</Button>}
                        {item && section.canAdd !== false && <Button type="button" variant="quiet" className="sm:ml-auto" busy={busy} onClick={() => setDeleting(true)}>Delete</Button>}
                    </div>
                </div>
            </form>
        </Panel>
        {deleting && <DeleteDialog section={section} item={item!} onClose={() => setDeleting(false)} onDeleted={text => done(list, text)} />}
    </>;
}

/** Fields under one title. Some have the same names as those of another part, such as "Products". */
function Part({ part, children }: { part?: Field["part"]; children: ReactNode }) {
    const id = useId();
    if (!part) return children;
    return (
        <fieldset className="min-w-0" aria-describedby={part.help && id}>
            <legend className="mb-2 text-heading font-bold tracking-[-0.015em]">{part.title}</legend>
            {part.help && <p id={id} className="mb-3 text-muted">{part.help}</p>}
            {children}
        </fieldset>
    );
}

/** These take the whole width of the form. */
const wide = ["textarea", "picker", "pictures"];

const messageOfForm = (error: ApiError | string) => typeof error === "string" ? error
    : error.status === 404 ? "This no longer exists. Somebody else has deleted it." : error.message;
