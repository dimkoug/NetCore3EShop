// What can be managed: the menu, lists and forms are all made from these descriptions.
import type { Field, Values } from "./fields";

export interface Section {
    /** Part of the address, here and in the API. */
    path: string;
    title: string;
    singular: string;
    group: "Sales" | "Catalogue" | "Content";
    /** The first one names the item and leads to its form. */
    columns: { name: string; label: string }[];
    fields: Field[];
    /** Values of something new, where they are not empty. */
    defaults?: Values;
    search?: boolean;
}

const title: Field = { name: "title", label: "Title", kind: "text", required: true };
const description: Field = { name: "description", label: "Description", kind: "textarea", required: true };
const tags: Field = { name: "selectedTags", label: "Tags", kind: "select", options: "tags", multiple: true };
const newPictures: Field = { name: "newMedia", label: "Pictures", kind: "pictures", help: "They are added to the pictures that are already there." };
const visibility: Field[] = [
    { name: "published", label: "Published", kind: "checkbox", help: "The public can see it." },
    { name: "deleted", label: "Deleted", kind: "checkbox", help: "Hidden, but kept. You can bring it back." },
];
const titleColumn = { name: "title", label: "Title" };

export const sections: Section[] = [
    { path: "brands", title: "Brands", singular: "brand", group: "Catalogue", columns: [titleColumn], fields: [title, ...visibility] },
    { path: "tags", title: "Tags", singular: "tag", group: "Catalogue", columns: [titleColumn], fields: [title, ...visibility] },
    {
        path: "blog-posts", title: "Blog posts", singular: "blog post", group: "Content", columns: [titleColumn],
        fields: [
            title, description, { name: "selectedCategories", label: "Categories", kind: "select", options: "blog-categories", multiple: true }, tags,
            newPictures, ...visibility,
        ],
    },
    {
        path: "blog-categories", title: "Blog categories", singular: "blog category", group: "Content",
        columns: [titleColumn, { name: "parentTitle", label: "Parent" }, { name: "hero", label: "Picture" }],
        fields: [
            title, { name: "parentId", label: "Parent", kind: "select", options: "blog-categories" }, { name: "hero", label: "Picture", kind: "picture" },
            ...visibility,
        ],
    },
    {
        path: "events", title: "Events", singular: "event", group: "Content",
        columns: [
            titleColumn, { name: "startDate", label: "Starts at" }, { name: "endDate", label: "Ends at" }, { name: "eventLocationTitle", label: "Location" },
        ],
        fields: [
            title, { name: "eventLocationId", label: "Location", kind: "select", options: "event-locations", required: true }, description,
            { name: "startDate", label: "Starts at", kind: "datetime", required: true }, { name: "endDate", label: "Ends at", kind: "datetime", required: true },
            tags, newPictures, ...visibility,
        ],
    },
    { path: "event-locations", title: "Event locations", singular: "event location", group: "Content", columns: [titleColumn], fields: [title, ...visibility] },
    {
        path: "appointments", title: "Appointments", singular: "appointment", group: "Content",
        columns: [titleColumn, { name: "startDate", label: "Starts at" }],
        fields: [title, { name: "startDate", label: "Starts at", kind: "datetime", required: true }, description, ...visibility],
    },
    {
        path: "press-releases", title: "Press releases", singular: "press release", group: "Content", columns: [titleColumn],
        fields: [title, description, { name: "mediaPath", label: "Picture", kind: "picture" }, ...visibility],
    },
    {
        path: "banners", title: "Banners", singular: "banner", group: "Content",
        columns: [{ name: "location", label: "Place" }, { name: "url", label: "Link" }, { name: "imagePath", label: "Picture" }],
        fields: [
            {
                name: "location", label: "Place", kind: "select", required: true,
                options: [{ value: "TOP", label: "Top" }, { value: "BOTTOM", label: "Bottom" }, { value: "LEFT", label: "Left" }, { value: "RIGHT", label: "Right" }],
            },
            { name: "url", label: "Link", kind: "text", help: "The page that a click opens, for example /products." },
            { name: "code", label: "Text", kind: "textarea", help: "Shown if there is no picture." },
            { name: "imagePath", label: "Picture", kind: "picture" }, ...visibility,
        ],
        defaults: { location: "TOP" },
    },
    {
        path: "media", title: "Media", singular: "media file", group: "Content", columns: [{ name: "mediaPath", label: "Picture" }],
        fields: [{ name: "mediaPath", label: "Picture", kind: "picture", required: true }, ...visibility],
    },
];

/** The groups of the menu that have something in them, in its order. */
export const groups = (["Sales", "Catalogue", "Content"] as const)
    .map(name => ({ name, sections: sections.filter(s => s.group === name) }))
    .filter(g => g.sections.length > 0);

const dateAndTime = new Intl.DateTimeFormat("en-IE", { dateStyle: "medium", timeStyle: "short" });

/** A value of an item as text for people. */
export function textOf(section: Section, name: string, item: Values) {
    const field = section.fields.find(f => f.name === name), value = item[name];
    if (value === null || value === undefined || value === "") return "";
    if (field?.kind === "datetime") return dateAndTime.format(new Date(String(value)));
    if (field?.kind === "select" && typeof field.options !== "string") return field.options.find(o => o.value === value)?.label ?? String(value);
    return String(value);
}

export const nameOf = (section: Section, item: Values) => textOf(section, section.columns[0]!.name, item) || "No title";
