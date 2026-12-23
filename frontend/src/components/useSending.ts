import { useState, type FormEvent } from "react";
import { ApiError } from "../api";
import { messageOf, useShop } from "../shop";

/** What sending needs: one request at a time, and the reason if it is refused. An ended sign-in leads to a new one. */
export function useSending() {
    const { expire } = useShop();
    const [error, setError] = useState<ApiError | Error>();
    const [busy, setBusy] = useState(false);

    async function send(work: () => Promise<void>) {
        setBusy(true);
        setError(undefined);
        try {
            await work();
        } catch (e) {
            if (e instanceof ApiError && e.status === 401) expire();
            else setError(e as Error);
        }
        setBusy(false);
    }
    const fields = error instanceof ApiError ? error.fields : {};
    /** The names of the fields that show their own messages. */
    const message = (...shown: string[]) => error && !shown.some(name => fields[name]) ? messageOf(error) : "";
    return { busy, fields, message, send, submit: (work: () => Promise<void>) => (event: FormEvent) => { event.preventDefault(); void send(work); } };
}
