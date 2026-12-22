// Rates a password while it is typed. Everything happens in the browser; nothing is sent anywhere.

const labels = ["Very weak", "Weak", "Fair", "Good", "Strong"];

/**
 * @param rules regular expressions the password has to match
 * @param zxcvbn the rating library, or undefined while it is not available
 * @returns score from 0 to 4 or null, a text for the visitor, and the positions of the unmet rules
 */
export function rate(password, email, rules, zxcvbn) {
    const unmet = rules.flatMap((rule, i) => new RegExp(rule, "s").test(password) ? [] : [i]);
    if (!password || !zxcvbn) return { score: null, text: "", unmet };

    // The library gets slow on very long input, and 100 characters is the most the server accepts.
    const { score, feedback } = zxcvbn(password.slice(0, 100), [email, ...email.split(/[@.]/)].filter(Boolean));
    const advice = unmet.length ? "Some requirements are missing."
        : score < 3 ? feedback.warning || feedback.suggestions[0] || ""
        : "";
    return { score, text: `${labels[score]}. ${advice}`.trim(), unmet };
}

function attach(box) {
    const field = document.getElementById(box.dataset.passwordField);
    const email = field.form.querySelector("[type=email]");
    const text = box.querySelector(".strength-text");
    const items = [...box.querySelectorAll("[data-rule]")];
    const rules = items.map(item => item.dataset.rule);

    const update = () => {
        const result = rate(field.value, email?.value ?? "", rules, window.zxcvbn);
        items.forEach((item, i) => item.classList.toggle("met", !result.unmet.includes(i)));
        box.dataset.score = result.score ?? "";
        text.textContent = result.text;
    };

    // The library holds 800 KB of common passwords, so it is only loaded once someone uses the field.
    // Password managers may fill the field without focusing it, hence both events.
    let requested = false;
    const load = () => {
        if (requested) return;
        requested = true;
        const script = document.createElement("script");
        script.src = box.dataset.zxcvbn;
        script.onload = update;
        document.head.append(script);
    };
    field.addEventListener("focus", load);
    field.addEventListener("input", load);
    field.addEventListener("input", update);
    email?.addEventListener("input", update);
}

if (typeof document !== "undefined") document.querySelectorAll("[data-password-field]").forEach(attach);
