import test from "node:test";
import assert from "node:assert/strict";
import { describe } from "../../ShopProject.MVC/wwwroot/js/order-notifications.js";

test("a notification names the customer and the amount", () => {
    assert.deepEqual(describe({ orderId: 7, customerName: "Eleni Demou", total: 1718.9 }),
        { title: "New order 7", text: "Eleni Demou, €1,718.90" });
});
