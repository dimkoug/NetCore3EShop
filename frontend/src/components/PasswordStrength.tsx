import { useEffect, useState } from "react";

/** The password rules of ASP.NET Identity, which the API checks again. */
const rules: [text: string, pattern: RegExp][] = [
    ["At least 10 characters", /^.{10,}$/s],
    ["An upper-case letter", /[A-Z]/],
    ["A lower-case letter", /[a-z]/],
    ["A digit", /\d/],
    ["A symbol", /[^A-Za-z0-9]/],
];
const labels = ["Very weak", "Weak", "Fair", "Good", "Strong"];
const colours = ["bg-danger", "bg-danger", "bg-amber-600", "bg-spruce", "bg-spruce"];

/** Rates the password in the browser; it is not sent anywhere for this. */
export function PasswordStrength({ password, email }: { password: string; email: string }) {
    // The library holds 800 KB of common passwords, so it is only loaded once someone starts typing.
    const [rate, setRate] = useState<typeof import("zxcvbn")>();
    const typing = password !== "";
    useEffect(() => {
        if (typing) import("zxcvbn").then(library => setRate(() => library.default), () => { /* the rules still show */ });
    }, [typing]);

    // It gets slow on very long input, and 100 characters is the most the server accepts.
    const result = typing && rate ? rate(password.slice(0, 100), [email, ...email.split(/[@.]/)].filter(Boolean)) : null;
    const filled = result ? Math.max(result.score, 1) : 0;
    return (
        <div>
            <div className="mb-1 grid grid-cols-4 gap-1" aria-hidden="true">
                {[1, 2, 3, 4].map(n => <span key={n} className={`h-1.5 rounded ${result && n <= filled ? colours[result.score] : "bg-line"}`} />)}
            </div>
            <p aria-live="polite" className="min-h-6 font-medium">
                {result && `${labels[result.score]}. ${result.score < 3 ? result.feedback.warning : ""}`.trim()}
            </p>
            <ul className="text-sm">
                {rules.map(([text, pattern]) => {
                    const met = pattern.test(password);
                    return (
                        <li key={text} data-met={met}
                            className={met ? "text-spruce before:mr-2 before:content-['✓']" : "text-muted before:mr-2 before:content-['•']"}>{text}</li>
                    );
                })}
            </ul>
        </div>
    );
}
