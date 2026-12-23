import { Panel } from "../ui/Panel";
import { Stars } from "../ui/Stars";
import type { Item } from "./manageApi";

/** Above the decision: what it is about. The words of a customer are not for the owner to change. */
export const ReviewText = ({ item }: { item?: Item }) => item ? (
    <Panel title={String(item.productTitle)} className="mb-4 max-w-3xl">
        <Stars value={Number(item.stars)} />
        <p className="font-semibold wrap-anywhere">{String(item.name)}</p>
        {item.text ? <p className="mt-2 wrap-anywhere whitespace-pre-line">{String(item.text)}</p> : <p className="mt-2 text-muted">Without a text.</p>}
    </Panel>
) : null;
