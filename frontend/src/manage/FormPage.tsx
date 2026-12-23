import { useEffect, useRef, useState, type ReactNode, type SubmitEvent } from "react";
import { useLocation, useNavigate, useSearchParams } from "react-router";
import { ApiError } from "../api";
import { messageOf } from "../shop";
import { Button, TextLink } from "../ui/Button";
import { FormError } from "../ui/Field";
import { PageHeader } from "../ui/PageHeader";
import { Panel } from "../ui/Panel";
import { DeleteDialog } from "./DeleteDialog";
import { emptyValue, FieldInput, valueFromAddress, valueToSend, type Values } from "./fields";
import { NotLoaded } from "./ListPage";
import { useManage, useManageApi, type Item } from "./manageApi";
import { nameOf, type Section } from "./sections";

/** Something new. The address can fill in fields: `?title=Fair`. */
export function NewPage({ section }: { section: Section }) {
    const [params] = useSearchParams();
    const [start] = useState(() => Object.fromEntries(section.fields.map(field =>
        [field.name, params.has(field.name) ? valueFromAddress(field, params) : section.defaults?.[field.name] ?? emptyValue(field)])));
    return <Form section={section} title={`New ${section.singular}`} start={start} />;
}

/** `children` come below the form, once it is there. */
export function EditPage({ section, id, children }: { section: Section; id: number; children?: ReactNode }) {
    const { data: item, error, retry } = useManageApi<Item>(`/${section.path}/${id}`);
    const title = `Edit ${section.singular}`;
    if (item) return <>
        <Form section={section} title={title} item={item} start={Object.fromEntries(section.fields.map(f => [f.name, item[f.name] ?? emptyValue(f)]))} />
        {children}
    </>;
    return <>
        <PageHeader title={title} />
        {error?.status === 404
            ? <Panel><p>This {section.singular} no longer exists. <TextLink to={`/manage/${section.path}`}>See all {section.title.toLowerCase()}</TextLink></p></Panel>
            : error && error.status !== 401 && <NotLoaded error={error} retry={retry} />}
    </>;
}

function Form({ section, title, item, start }: { section: Section; title: string; item?: Item; start: Values }) {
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

    const visible = section.fields.filter(field => field.showWhen?.(values) ?? true);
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
        for (const field of section.fields) if (!visible.includes(field)) delete body[field.name];

        sending.current = true;
        setBusy(true);
        setError("");
        try {
            const id = item
                ? (await send(`/${section.path}/${item.id}`, { method: "PUT", body }), item.id)
                : (await send<{ id: number }>(`/${section.path}`, { method: "POST", body })).id;
            const text = `“${nameOf(section, body)}” is saved.`;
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
        <Panel className="max-w-3xl">
            <form onSubmit={save} className="@container">
                <div className="grid items-start gap-x-5 gap-y-4 @min-[36rem]:grid-cols-2">
                    {visible.map(field => (
                        <div key={field.name} className={`min-w-0 ${wide.includes(field.kind) ? "@min-[36rem]:col-span-2" : field.name === "published" ? "@min-[36rem]:col-start-1" : ""}`}>
                            <FieldInput field={field} value={values[field.name]} error={byField[field.name]}
                                self={item && { section: section.path, id: item.id }}
                                onChange={value => setValues(all => ({ ...all, [field.name]: value }))}
                                onBusy={started => setUploads(n => n + (started ? 1 : -1))} />
                        </div>
                    ))}
                </div>
                {/* Beside the buttons, because the top of a long form is out of sight. */}
                <div className="mt-5 space-y-4">
                    <FormError message={message} />
                    <div className="flex flex-wrap gap-3">
                        <Button variant="primary" busy={busy || uploads > 0}>Save</Button>
                        <Button value="stay" busy={busy || uploads > 0}>Save and keep editing</Button>
                        <Button value="new" busy={busy || uploads > 0}>Save and add another</Button>
                        {item && <Button type="button" variant="quiet" className="sm:ml-auto" busy={busy} onClick={() => setDeleting(true)}>Delete</Button>}
                    </div>
                </div>
            </form>
        </Panel>
        {deleting && <DeleteDialog section={section} item={item!} onClose={() => setDeleting(false)} onDeleted={text => done(list, text)} />}
    </>;
}

/** These take the whole width of the form. */
const wide = ["textarea", "picker", "pictures"];

const messageOfForm = (error: ApiError | string) => typeof error === "string" ? error
    : error.status === 404 ? "This no longer exists. Somebody else has deleted it." : error.message;
