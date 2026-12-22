// Shows only the fields that the chosen type, audience and activation use. data-when="Type=Bundle Gift" names the
// select box and the choices for which a part of the form is needed. The server ignores the fields of other choices.
const parts = [...document.querySelectorAll("[data-when]")].map(element => {
    const [name, values] = element.dataset.when.split("=");
    return { element, select: document.getElementById(name), values: values.split(" ") };
});

function update() {
    for (const { element, select, values } of parts) element.hidden = !values.includes(select.value);
}

for (const select of new Set(parts.map(part => part.select))) select.addEventListener("change", update);
update();
