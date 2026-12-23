import { money } from "../api";
import type { Item } from "./manageApi";

/** Above the form of a customer, which only takes changes: an order at the same moment must not be undone by a new balance. */
export function Balance({ item }: { item?: Item }) {
    return item && <p className="mb-4 wrap-anywhere">{`${item.email} has ${item.points} points and ${money(Number(item.credit))} credit.`}</p>;
}
