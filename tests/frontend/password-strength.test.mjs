// Run with: node --test tests/frontend/password-strength.test.mjs
import test from "node:test";
import assert from "node:assert/strict";
import { createRequire } from "node:module";
import { rate } from "../../ShopProject.MVC/wwwroot/js/password-strength.js";

const zxcvbn = createRequire(import.meta.url)("../../ShopProject.MVC/wwwroot/lib/zxcvbn/zxcvbn.js");
const rules = ["^.{6,}$", "[A-Z]", "[a-z]", "[0-9]", "[^A-Za-z0-9]"];
const check = (password, email = "") => rate(password, email, rules, zxcvbn);

test("an empty password has no rating", () => {
    const result = check("");
    assert.equal(result.score, null);
    assert.equal(result.text, "");
});

test("a well-known password is weak even when it meets every rule", () => {
    const result = check("Password1!");
    assert.deepEqual(result.unmet, []);
    assert.ok(result.score <= 1, `score ${result.score}`);
});

test("a long random password is strong", () => {
    const result = check("kT9#vuLq2!mZ");
    assert.equal(result.score, 4);
    assert.equal(result.text, "Strong.");
});

test("unmet rules are reported by position", () => {
    assert.deepEqual(check("abcdefgh").unmet, [1, 3, 4]);
});

test("a strong password that the server would refuse says so", () => {
    const result = check("correct horse battery staple");
    assert.match(result.text, /requirements are missing/);
});

test("a password made from the visitor's email address is rated lower", () => {
    assert.ok(check("Kalliopi.Demou7", "kalliopi.demou@example.com").score < check("Kalliopi.Demou7").score);
});

test("without the rating library only the rules are checked", () => {
    assert.deepEqual(rate("abc", "", rules, undefined), { score: null, text: "", unmet: [0, 1, 3, 4] });
});

test("very long input is rated quickly", () => {
    const start = performance.now();
    check("aB3$".repeat(5000));
    assert.ok(performance.now() - start < 1000);
});
