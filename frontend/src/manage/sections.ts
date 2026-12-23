// What can be managed: the menu, lists and forms are all made from these descriptions.
import { money } from "../api";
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

const order: Field = { name: "order", label: "Order", kind: "number", required: true, help: "Lower numbers come first." };

export const sections: Section[] = [
    {
        path: "products", title: "Products", singular: "product", group: "Catalogue", search: true,
        columns: [titleColumn, { name: "brandTitle", label: "Brand" }, { name: "price", label: "Price" }, { name: "parentTitle", label: "Goes well with" }],
        fields: [
            title, { name: "brandId", label: "Brand", kind: "select", options: "brands", required: true },
            { name: "price", label: "Price in euros", kind: "money", required: true }, order, { ...description, required: false },
            {
                name: "selectedCategories", label: "Categories", kind: "select", options: "shop-categories", multiple: true, lowest: true,
                help: "At least one. Only categories without others below them can have products.",
            },
            tags,
            {
                name: "parentId", label: "Goes well with", kind: "picker", source: "products",
                help: "This product is then shown on the page of the chosen one.",
            },
            { name: "hero", label: "Main picture", kind: "picture" }, { ...newPictures, label: "More pictures" }, ...visibility,
            { name: "featured", label: "Featured", kind: "checkbox", help: "Shown on the front page." },
        ],
        defaults: { order: 0 },
    },
    {
        path: "shop-categories", title: "Shop categories", singular: "shop category", group: "Catalogue", columns: [titleColumn],
        fields: [
            title, { name: "parentId", label: "Parent", kind: "select", options: "shop-categories" },
            { ...order, help: "Lower numbers come first among the categories with the same parent." },
            { name: "hero", label: "Picture", kind: "picture", help: "Shown on the front page." }, ...visibility,
        ],
        defaults: { order: 0 },
    },
    { path: "brands", title: "Brands", singular: "brand", group: "Catalogue", columns: [titleColumn], fields: [title, ...visibility] },
    {
        path: "features", title: "Product features", singular: "product feature", group: "Catalogue", columns: [titleColumn],
        fields: [
            title,
            {
                name: "selectedCategories", label: "Categories", kind: "select", options: "shop-categories", multiple: true,
                help: "At least one. Customers can filter by the feature there.",
            },
            ...visibility,
        ],
    },
    {
        path: "feature-attributes", title: "Feature values", singular: "feature value", group: "Catalogue",
        columns: [titleColumn, { name: "featureTitle", label: "Feature" }],
        fields: [title, { name: "featureId", label: "Feature", kind: "select", options: "features", required: true }, ...visibility],
    },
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
    if (field?.kind === "money") return money(Number(value));
    if (field?.kind === "datetime") return dateAndTime.format(new Date(String(value)));
    if (field?.kind === "select" && typeof field.options !== "string") return field.options.find(o => o.value === value)?.label ?? String(value);
    return String(value);
}

export const nameOf = (section: Section, item: Values) => textOf(section, section.columns[0]!.name, item) || "No title";
