import test from "node:test";
import assert from "node:assert/strict";
import { choose, summary } from "../../ShopProject.MVC/wwwroot/js/picker.js";

const phone = { id: 1, title: "Phone" }, cover = { id: 2, title: "Case" };

test("a field for several products collects them, each once", () => {
    assert.deepEqual(choose([phone], cover, true), [phone, cover]);
    assert.deepEqual(choose([phone, cover], phone, true), [phone, cover]);
});

test("a field for one product replaces it", () => {
    assert.deepEqual(choose([phone], cover, false), [cover]);
});

test("the number of results is told, and that there may be more", () => {
    assert.equal(summary(0, "product"), "No product found.");
    assert.equal(summary(1, "product"), "1 product found.");
    assert.equal(summary(7, "customer"), "7 customers found.");
    assert.equal(summary(20, "product"), "The first 20 products. Type more to narrow them down.");
});
