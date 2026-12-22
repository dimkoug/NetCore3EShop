// A form field that looks products or customers up. The chosen ones are hidden inputs, which the form sends.
const limit = 20; // as many as the server answers with

/** The chosen ones after picking another. */
export function choose(chosen, item, multiple) {
    if (!multiple) return [item];
    return chosen.some(p => p.id === item.id) ? chosen : [...chosen, item];
}

export function summary(count, noun) {
    if (count === 0) return `No ${noun} found.`;
    if (count >= limit) return `The first ${limit} ${noun}s. Type more to narrow them down.`;
    return count === 1 ? `1 ${noun} found.` : `${count} ${noun}s found.`;
}

function start(field) {
    const { picker: name, noun, multiple, url } = field.dataset;
    const [list, search, status, results] = field.children;
    let chosen = [...list.children].map(row => ({ id: Number(row.querySelector("input").value), title: row.querySelector("span").textContent }));
    let timer, request;

    function element(tag, properties) {
        return Object.assign(document.createElement(tag), properties);
    }

    function show() {
        list.replaceChildren(...chosen.map(item => {
            const row = element("li", { className: "d-flex align-items-center gap-2 mb-1" });
            const remove = element("button", { type: "button", className: "btn btn-sm btn-link", textContent: "Remove" });
            remove.setAttribute("aria-label", `Remove ${item.title}`);
            remove.addEventListener("click", () => {
                chosen = chosen.filter(p => p !== item);
                show();
                search.focus();
            });
            row.append(element("input", { type: "hidden", name, value: item.id }), element("span", { textContent: item.title }), remove);
            return row;
        }));
    }

    function clear(message = "") {
        clearTimeout(timer);
        request?.abort();
        results.replaceChildren();
        status.textContent = message;
    }

    async function find() {
        const text = search.value.trim();
        clear();
        if (!text) return;
        const current = request = new AbortController();
        try {
            const response = await fetch(`${url}?q=${encodeURIComponent(text)}`, { signal: current.signal });
            if (!response.ok) throw new Error(response.statusText);
            const found = await response.json();
            status.textContent = summary(found.length, noun);
            results.replaceChildren(...found.map(item => {
                const option = element("button", { type: "button", className: "list-group-item list-group-item-action", textContent: item.title });
                option.addEventListener("click", () => {
                    chosen = choose(chosen, item, multiple === "true");
                    show();
                    search.value = "";
                    clear(`${item.title} is chosen.`);
                    search.focus();
                });
                return option;
            }));
        } catch (error) {
            if (!current.signal.aborted) status.textContent = `The ${noun}s could not be loaded. Try again.`;
        }
    }

    search.addEventListener("input", () => {
        clearTimeout(timer);
        timer = setTimeout(find, 250);
    });
    // Enter searches at once instead of saving the form.
    search.addEventListener("keydown", event => {
        if (event.key !== "Enter") return;
        event.preventDefault();
        find();
    });
    show();
}

if (typeof document !== "undefined") document.querySelectorAll("[data-picker]").forEach(start);
