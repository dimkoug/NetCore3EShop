// The category tree of the management area. A category moves on the page first; if the shop refuses, it goes back.

/** Sends a move that is already visible. Tells whether it was saved. */
export async function save(title, { post, undo, say }) {
    let message = `${title} could not be moved. Load the page again and retry.`;
    try {
        const response = await post();
        // A redirect leads to the sign-in page.
        if (response.ok && !response.redirected) {
            say(`${title} is moved.`, false);
            return true;
        }
        if (response.status === 400) message = (await response.json()).message ?? message;
    } catch {
        // No connection, or an answer that is not from the shop: the message above fits.
    }
    undo();
    say(message, true);
    return false;
}

function start(tree) {
    const status = document.getElementById("category-status");
    const token = tree.querySelector("[name=__RequestVerificationToken]").value;
    const lists = [];
    let from, saving = false;

    const place = item => ({ list: item.parentElement, next: item.nextElementSibling });

    function say(text, failed) {
        status.textContent = text;
        status.classList.toggle("text-danger", failed);
    }

    /** The first cannot go up, the last cannot go down, and nothing moves while a change is being saved. */
    function refresh() {
        for (const button of tree.querySelectorAll("[data-move]")) {
            const item = button.closest("li");
            button.disabled = saving || !(button.dataset.move === "up" ? item.previousElementSibling : item.nextElementSibling);
        }
        lists.forEach(list => list.option("disabled", saving));
    }

    async function moved(item, before) {
        const list = item.parentElement;
        if (before.list === list && before.next === item.nextElementSibling) return;
        const body = new URLSearchParams({ __RequestVerificationToken: token, id: item.dataset.id, parentId: list.dataset.parent });
        for (const sibling of list.children) body.append("siblings", sibling.dataset.id);
        saving = true;
        refresh();
        say("Saving...", false);
        await save(item.dataset.title, {
            post: () => fetch(tree.dataset.url, { method: "POST", body }),
            undo: () => before.list.insertBefore(item, before.next),
            say
        });
        saving = false;
        refresh();
    }

    tree.addEventListener("click", async event => {
        const button = event.target.closest("[data-move]");
        if (!button) return;
        const item = button.closest("li"), before = place(item);
        if (button.dataset.move === "up") item.previousElementSibling.before(item);
        else item.nextElementSibling.after(item);
        await moved(item, before);
        // The button lost the focus while it was off. At the end of the list only the other one is left.
        (button.disabled ? item.querySelector("[data-move]:not(:disabled)") : button)?.focus();
    });

    for (const list of tree.querySelectorAll("ul"))
        lists.push(new window.Sortable(list, {
            group: "categories",
            handle: ".category-handle",
            animation: 150,
            fallbackOnBody: true,
            invertSwap: true,
            emptyInsertThreshold: 12,
            onStart: event => {
                from = place(event.item);
                tree.classList.add("moving");
            },
            onEnd: event => {
                tree.classList.remove("moving");
                moved(event.item, from);
            }
        }));
    refresh();
}

if (typeof document !== "undefined") document.querySelectorAll("[data-category-tree]").forEach(start);
