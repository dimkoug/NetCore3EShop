import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import { ApiError } from "../api";
import { messageOf } from "../shop";
import { Button } from "../ui/Button";
import { Choice as Box, Field as Input } from "../ui/Field";
import { pictureAddress, useManage, useManageApi, type Option, type Upload } from "./manageApi";

export type Values = Record<string, unknown>;

/** A choice with `kept` stays where it is already chosen, but cannot be chosen anew. */
export interface Choice { value: string; label: string; kept?: boolean }

/**
 * One field of a form. `requiredWhen` is for fields that are only required together with others. `part` puts fields that follow
 * each other under one title. For numbers, `empty` is what an empty field means, and `negative` allows amounts below 0. For
 * lists, `options` are the choices, or the section whose items can be chosen, with `lowest` only categories for products;
 * `none` is the name of no choice.
 */
export type Field = {
    name: string; label: string; help?: string; required?: boolean; part?: { title: string; help?: string };
    showWhen?: (values: Values) => boolean; requiredWhen?: (values: Values) => boolean;
} & (
    | { kind: "text" | "textarea" | "checkbox" | "date" | "datetime" | "picture" | "pictures" }
    | { kind: "number" | "money"; empty?: number; negative?: boolean }
    | { kind: "select"; options: string | Choice[]; multiple?: boolean; lowest?: boolean; none?: string }
    | { kind: "picker"; source: "products" | "customers"; multiple?: boolean });

const isMany = (field: Field) => field.kind === "pictures" || ("multiple" in field && field.multiple === true);

/** What a field has while nothing is entered. */
export const emptyValue = (field: Field) => field.kind === "checkbox" ? false : isMany(field) ? [] : null;

/** The value for the API. While somebody types, numbers are texts, or "1." could not become "1.5". */
export function valueToSend(field: Field, value: unknown) {
    if (field.kind === "number" || field.kind === "money") return value === "" || value === null ? field.empty ?? null : Number(value);
    return value === "" && !field.required ? null : value;
}

/** The value in an address such as `/manage/events/new?title=Fair&selectedTags=1`. */
export function valueFromAddress(field: Field, params: URLSearchParams) {
    const all = params.getAll(field.name);
    const byId = field.kind === "picker" || (field.kind === "select" && typeof field.options === "string");
    const read = (text: string) => byId ? Number(text) : text;
    if (isMany(field)) return all.map(read);
    return field.kind === "checkbox" ? all[0] === "true" : all[0] ? read(all[0]) : null;
}

interface InputProps {
    field: Field; value: unknown; error?: string; onChange: (value: unknown) => void;
    /** Called with true when an upload starts and with false when it ends. */
    onBusy: (busy: boolean) => void;
    /** The item that is edited, which cannot be chosen as its own parent. */
    self?: { section: string; id: number };
}

export function FieldInput(props: InputProps) {
    const { field, value, error, onChange, self } = props;
    const text = { label: field.label, name: field.name, help: field.help, error, optional: !field.required };
    switch (field.kind) {
        case "text":
            return <Input {...text} autoComplete="off" value={String(value ?? "")} onChange={e => onChange(e.target.value)} />;
        case "textarea":
            return <Input {...text} as="textarea" value={String(value ?? "")} onChange={e => onChange(e.target.value)} />;
        case "number":
        case "money":
            return <Input {...text} type="number" step={field.kind === "money" ? 0.01 : 1} min={field.kind === "money" && !field.negative ? 0 : undefined} value={String(value ?? "")} onChange={e => onChange(e.target.value)} />;
        case "date":
            return <Input {...text} type="date" value={String(value ?? "")} onChange={e => onChange(e.target.value)} />;
        case "datetime":
            // The input knows no seconds. A stored time keeps them until it is changed.
            return <Input {...text} type="datetime-local" value={String(value ?? "").slice(0, 16)} onChange={e => onChange(e.target.value && `${e.target.value}:00`)} />;
        case "checkbox":
            return <Box type="checkbox" name={field.name} help={field.help} error={error} checked={value === true} onChange={e => onChange(e.target.checked)}>{field.label}</Box>;
        case "select":
            if (typeof field.options === "string") return <OptionsOfSection {...props} section={field.options} without={self?.section === field.options ? self.id : undefined} />;
            return <FixedOptions {...props} choices={field.options} />;
        case "picker":
            return <Picker {...props} source={field.source} without={self?.section === field.source ? self.id : undefined} />;
        case "picture":
            return <Picture {...props} />;
        case "pictures":
            return <Pictures {...props} />;
    }
}

type Choices = { id: string | number; title: string }[];

function FixedOptions({ choices, ...props }: InputProps & { choices: Choice[] }) {
    const [atStart] = useState(props.value);
    return <Select {...props} options={choices.filter(c => !c.kept || c.value === atStart).map(c => ({ id: c.value, title: c.label }))} />;
}

function OptionsOfSection({ section, without, ...props }: InputProps & { section: string; without?: number }) {
    const { data, error, loading, retry } = useManageApi<Option[]>(`/${section}/options`);
    const { field, value } = props;
    // One that was chosen before others came below it stays in the list, or nobody could take it away.
    const [atStart] = useState(value);
    const fits = (o: Option) => !("lowest" in field && field.lowest) || o.lowest || (Array.isArray(atStart) && atStart.includes(o.id));
    return (
        <div>
            <Select {...props} loading={loading} options={data?.filter(o => o.id !== without && fits(o))} />
            {error && <p role="alert" className="mt-1">The choices could not be loaded. <Button type="button" variant="quiet" onClick={retry}>Try again</Button></p>}
        </div>
    );
}

interface OptionsProps {
    /** Missing while they load. What is chosen already stays chosen meanwhile. */
    options?: Choices;
    loading?: boolean;
}

function Select({ field, value, error, onChange, options, loading }: InputProps & OptionsProps) {
    if (isMany(field)) return <Checkboxes field={field} error={error} value={value as Choices[number]["id"][]} onChange={onChange} options={options} loading={loading} />;
    const chosen = value as string | number | null;
    return (
        <Input as="select" label={field.label} name={field.name} help={field.help} error={error} optional={!field.required} value={chosen ?? ""}
            onChange={e => onChange(e.target.value === "" ? null : typeof options![0]!.id === "number" ? Number(e.target.value) : e.target.value)}>
            <option value="">{field.required ? "Choose…" : "none" in field && field.none || "None"}</option>
            {chosen !== null && !options?.some(o => o.id === chosen) && <option value={chosen}>{options ? `Number ${chosen}` : "Loading…"}</option>}
            {options?.map(({ id, title }) => <option key={id} value={id}>{title}</option>)}
        </Input>
    );
}

/** Instead of a list with several choices, which hardly anybody can use with a mouse. */
function Checkboxes({ field, value, error, onChange, options, loading }: Omit<InputProps, "onBusy" | "value"> & OptionsProps & { value: Choices[number]["id"][] }) {
    return (
        <Group field={field} error={error}>
            {(options || loading) && <div className="max-h-56 overflow-y-auto rounded-md border border-control px-3 py-1">
                {!options && <p className="py-1.5 text-muted">Loading…</p>}
                {options?.length === 0 && <p className="py-1.5 text-muted">There is nothing to choose yet.</p>}
                {options?.map(({ id, title }) => (
                    <Box key={id} type="checkbox" checked={value.includes(id)}
                        onChange={e => onChange(e.target.checked ? [...value, id] : value.filter(v => v !== id))}><span className="wrap-anywhere">{title}</span></Box>
                ))}
            </div>}
        </Group>
    );
}

/** Several inputs under one name. */
function Group({ field, error, children }: { field: Field; error?: string; children: ReactNode }) {
    const id = useId();
    return (
        <fieldset aria-describedby={[field.help && `${id}-help`, error && `${id}-error`].filter(Boolean).join(" ") || undefined}>
            <legend className="mb-1 font-semibold">{field.label}</legend>
            {children}
            {field.help && <p id={`${id}-help`} className="mt-1 text-[0.9em] text-muted">{field.help}</p>}
            {error && <p id={`${id}-error`} className="mt-1 font-semibold text-bad">{error}</p>}
        </fieldset>
    );
}

/** For lists too long for a select box: finds by text and shows what is chosen. */
function Picker({ field, value, error, onChange, source, without }: InputProps & { source: string; without?: number }) {
    const many = isMany(field);
    const chosen = many ? value as number[] : value === null ? [] : [value as number];
    const [atStart] = useState(chosen);
    const start = useManageApi<Option[]>(atStart.length ? `/${source}/options?${new URLSearchParams(atStart.map(id => ["ids", String(id)]))}` : null);
    const [added, setAdded] = useState<Option[]>([]);
    const titles = new Map([...start.data ?? [], ...added].map(o => [o.id, o.title]));

    const [text, setText] = useState("");
    const [query, setQuery] = useState("");
    useEffect(() => {
        const timer = setTimeout(() => setQuery(text.trim()), 250);
        return () => clearTimeout(timer);
    }, [text]);
    const found = useManageApi<Option[]>(query ? `/${source}/options?${new URLSearchParams({ q: query })}` : null);
    const fitting = found.data?.filter(o => o.id !== without) ?? [];
    const choices = fitting.filter(o => !chosen.includes(o.id));

    function choose(option: Option) {
        setAdded([...added, option]);
        onChange(many ? [...chosen, option.id] : option.id);
        if (!many) setText("");
    }

    return (
        <Group field={field} error={error}>
            {chosen.length > 0 && (
                <ul className="mb-2 flex flex-wrap gap-2">
                    {chosen.map(id => {
                        const title = titles.get(id) ?? (start.loading ? "Loading…" : `Number ${id}`);
                        return (
                            <li key={id} className="flex items-center gap-1 rounded-md bg-quiet pl-3">
                                <span className="wrap-anywhere">{title}</span>
                                <Button type="button" variant="quiet" aria-label={`Remove ${title}`} onClick={() => onChange(many ? chosen.filter(c => c !== id) : null)}>Remove</Button>
                            </li>
                        );
                    })}
                </ul>
            )}
            <input type="search" aria-label={field.label} placeholder={`Search ${source}`} value={text} onChange={e => setText(e.target.value)}
                // Enter here means "search", not "save the form".
                onKeyDown={e => { if (e.key === "Enter") e.preventDefault(); }}
                className="block min-h-control w-full rounded-md border border-control bg-panel px-3 py-1.5 placeholder:text-muted" />
            <div role="status">
                {query && found.error && <p className="mt-1 text-bad">{messageOf(found.error)}</p>}
                {query && !found.loading && !found.error && choices.length === 0 && <p className="mt-1 text-muted">{fitting.length ? "All of these are chosen." : "Nothing found."}</p>}
            </div>
            {query && choices.length > 0 && (
                <ul className="mt-1 max-h-56 overflow-y-auto rounded-md border border-line">
                    {choices.map(option => (
                        <li key={option.id}>
                            <button type="button" onClick={() => choose(option)} className="min-h-control w-full px-3 py-1 text-left wrap-anywhere -outline-offset-3! hover:bg-quiet">{option.title}</button>
                        </li>
                    ))}
                </ul>
            )}
        </Group>
    );
}

const maxMegabytes = 10;

function useUpload(onBusy: (busy: boolean) => void) {
    const { send } = useManage();
    const [error, setError] = useState("");
    const [busy, setBusy] = useState(false);

    /** Answers with those that arrived. The others are in `error`. */
    async function upload(files: File[]) {
        const arrived: Upload[] = [], errors: string[] = [];
        setError("");
        setBusy(true);
        onBusy(true);
        for (const file of files) {
            const tooLarge = `${file.name} is larger than ${maxMegabytes} MB.`;
            if (file.size > maxMegabytes * 1024 * 1024) {
                errors.push(tooLarge);
                continue;
            }
            const body = new FormData();
            body.append("file", file);
            try {
                arrived.push(await send<Upload>("/uploads", { method: "POST", body }));
            } catch (e) {
                // nginx stops very large ones before the API can explain it.
                errors.push(e instanceof ApiError && e.status === 413 ? tooLarge : messageOf(e));
            }
        }
        setError(errors.join(" "));
        setBusy(false);
        onBusy(false);
        return arrived;
    }
    return { upload, error, busy };
}

function FileInput({ field, required, multiple, error, busy, onFiles }: { field: Field; required: boolean; multiple?: boolean; error?: string; busy: boolean; onFiles: (files: File[]) => void }) {
    return <>
        <Input label={field.label} type="file" accept="image/jpeg,image/png,image/gif,image/webp,image/avif" multiple={multiple} optional={!field.required} required={required}
            help={field.help} error={error} onChange={e => {
                const files = Array.from(e.target.files ?? []);
                // So that the same file can be chosen again, and the browser does not name one that was refused.
                e.target.value = "";
                if (files.length && !busy) onFiles(files);
            }} />
        <p role="status" className="text-muted">{busy && "Uploading…"}</p>
    </>;
}

const frame = "size-24 shrink-0 rounded-md bg-picture object-contain p-1";

function Picture({ field, value, error, onChange, onBusy }: InputProps) {
    const uploading = useUpload(onBusy);
    const name = value as string | null;
    return (
        <div>
            <FileInput field={field} required={field.required === true && !name} busy={uploading.busy} error={uploading.error || error}
                onFiles={async files => {
                    const [picture] = await uploading.upload(files);
                    if (picture) onChange(picture.name);
                }} />
            {name && (
                <div className="mt-2 flex items-center gap-3">
                    <img src={pictureAddress(name)} alt="Chosen picture" className={frame} />
                    {!field.required && <Button type="button" variant="quiet" onClick={() => onChange(null)}>Remove picture</Button>}
                </div>
            )}
        </div>
    );
}

function Pictures({ field, value, error, onChange, onBusy }: InputProps) {
    const uploading = useUpload(onBusy);
    const names = value as string[];
    // Others can be taken away while one is on its way.
    const latest = useRef(names);
    useEffect(() => { latest.current = names; }, [names]);
    return (
        <div>
            <FileInput field={field} required={field.required === true && names.length === 0} multiple busy={uploading.busy} error={uploading.error || error}
                onFiles={async files => {
                    const arrived = await uploading.upload(files);
                    if (arrived.length) onChange([...latest.current, ...arrived.map(p => p.name)]);
                }} />
            {names.length > 0 && (
                <ul className="mt-2 flex flex-wrap gap-3">
                    {names.map((name, i) => (
                        <li key={i} className="flex flex-col items-center">
                            <img src={pictureAddress(name)} alt={`Chosen picture ${i + 1}`} className={frame} />
                            <Button type="button" variant="quiet" aria-label={`Remove picture ${i + 1}`} onClick={() => onChange(names.filter((_, j) => j !== i))}>Remove</Button>
                        </li>
                    ))}
                </ul>
            )}
        </div>
    );
}
