import { useState } from "react";
import { ApiError } from "../api";
import { messageOf } from "../shop";
import { Button } from "../ui/Button";
import { Dialog } from "../ui/Dialog";
import { FormError } from "../ui/Field";
import { useManage, type Item } from "./manageApi";
import { nameOf, type Section } from "./sections";

interface DeleteDialogProps { section: Section; item: Item; onClose: () => void; onDeleted: (message: string) => void }

export function DeleteDialog({ section, item, onClose, onDeleted }: DeleteDialogProps) {
    const { send } = useManage();
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState("");
    const name = nameOf(section, item);

    async function remove() {
        setBusy(true);
        setError("");
        try {
            await send(`/${section.path}/${item.id}`, { method: "DELETE" });
        } catch (e) {
            // Somebody else was faster, and the result is the same.
            if (!(e instanceof ApiError && e.status === 404)) {
                setError(messageOf(e));
                setBusy(false);
                return;
            }
        }
        onDeleted(`“${name}” is deleted.`);
    }

    return (
        <Dialog title={`Delete ${section.singular}`} onClose={onClose} busy={busy}>
            <div className="space-y-4">
                <FormError message={error} />
                <p className="wrap-anywhere">Delete <strong>{name}</strong>? This cannot be undone.</p>
                <div className="flex flex-wrap gap-3">
                    <Button type="button" variant="danger" busy={busy} onClick={remove}>Delete</Button>
                    <Button type="button" busy={busy} onClick={onClose} data-autofocus>Cancel</Button>
                </div>
            </div>
        </Dialog>
    );
}
