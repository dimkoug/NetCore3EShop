import test from "node:test";
import assert from "node:assert/strict";
import { save } from "../../ShopProject.MVC/wwwroot/js/category-tree.js";

const answer = (status, body, redirected = false) => ({ ok: status < 400, status, redirected, json: async () => body });

async function saveWith(post) {
    const log = [];
    const saved = await save("Shoes", { post, undo: () => log.push("undo"), say: (text, failed) => log.push([text, failed]) });
    return { saved, log };
}

test("a saved move stays where it is", async () => {
    assert.deepEqual(await saveWith(async () => answer(204)), { saved: true, log: [["Shoes is moved.", false]] });
});

test("a refused move goes back and says why", async () => {
    const result = await saveWith(async () => answer(400, { message: "The chosen parent has products." }));
    assert.deepEqual(result, { saved: false, log: ["undo", ["The chosen parent has products.", true]] });
});

test("a move that did not reach the shop goes back", async () => {
    const message = "Shoes could not be moved. Load the page again and retry.";
    const failures = [
        async () => { throw new TypeError("network"); },
        async () => answer(500),
        async () => ({ ...answer(400), json: async () => { throw new SyntaxError("html"); } }),
        // Signed out in the meantime: the answer is the sign-in page.
        async () => answer(200, {}, true)
    ];
    for (const post of failures)
        assert.deepEqual(await saveWith(post), { saved: false, log: ["undo", [message, true]] });
});
