// A form field that looks products up by title. The chosen ones are hidden inputs, which the form sends.
const limit = 20; // as many as the server answers with

/** The chosen products after picking another one. */
export function choose(chosen, product, multiple) {
    if (!multiple) return [product];
    return chosen.some(p => p.id === product.id) ? chosen : [...chosen, product];
}

export function summary(count) {
    if (count === 0) return "No product has this title.";
    if (count >= limit) return `The first ${limit} products. Type more to narrow them down.`;
    return count === 1 ? "1 product found." : `${count} products found.`;
}

function start(field) {
    const { productPicker: name, multiple, url } = field.dataset;
    const [list, search, status, results] = field.children;
    let chosen = [...list.children].map(item => ({ id: Number(item.querySelector("input").value), title: item.querySelector("span").textContent }));
    let timer, request;

    function element(tag, properties) {
        return Object.assign(document.createElement(tag), properties);
    }

    function show() {
        list.replaceChildren(...chosen.map(product => {
            const item = element("li", { className: "d-flex align-items-center gap-2 mb-1" });
            const remove = element("button", { type: "button", className: "btn btn-sm btn-link", textContent: "Remove" });
            remove.setAttribute("aria-label", `Remove ${product.title}`);
            remove.addEventListener("click", () => {
                chosen = chosen.filter(p => p !== product);
                show();
                search.focus();
            });
            item.append(element("input", { type: "hidden", name, value: product.id }), element("span", { textContent: product.title }), remove);
            return item;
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
            const products = await response.json();
            status.textContent = summary(products.length);
            results.replaceChildren(...products.map(product => {
                const option = element("button", { type: "button", className: "list-group-item list-group-item-action", textContent: product.title });
                option.addEventListener("click", () => {
                    chosen = choose(chosen, product, multiple === "true");
                    show();
                    search.value = "";
                    clear(`${product.title} is chosen.`);
                    search.focus();
                });
                return option;
            }));
        } catch (error) {
            if (!current.signal.aborted) status.textContent = "The products could not be loaded. Try again.";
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

if (typeof document !== "undefined") document.querySelectorAll("[data-product-picker]").forEach(start);
