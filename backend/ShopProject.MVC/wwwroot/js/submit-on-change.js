// Sends a form as soon as something in it is chosen. Without scripts, the form shows a button instead.

export function attach(form) {
    form.addEventListener("change", () => form.requestSubmit());
}

if (typeof document !== "undefined") document.querySelectorAll("form[data-submit-on-change]").forEach(attach);
