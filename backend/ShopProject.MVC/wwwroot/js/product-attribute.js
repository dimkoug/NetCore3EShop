// Choosing a category narrows the features, choosing a feature narrows its values.

const form = document.querySelector("form[data-features]");
const feature = document.getElementById("feature");
const value = document.getElementById("FeatureAttributeId");

async function fill(select, empty, url) {
    const items = url ? await (await fetch(url)).json() : [];
    select.replaceChildren(new Option("Select", empty), ...items.map(i => new Option(i.title, i.id)));
}

document.getElementById("category").addEventListener("change", e => {
    fill(feature, "", e.target.value && `${form.dataset.features}?id=${e.target.value}`);
    fill(value, "0");
});
feature.addEventListener("change", e =>
    fill(value, "0", e.target.value && `${form.dataset.values}?id=${e.target.value}`));
