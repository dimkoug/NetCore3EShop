import { useCallback, useState } from "react";
import { useSearchParams } from "react-router";
import { request, useApi, useLoaded, type MyReview, type Review, type Token } from "../api";
import { useShop } from "../shop";
import { Button } from "../ui/Button";
import { Field, FormError } from "../ui/Field";
import { Pager } from "../ui/Pager";
import { Panel } from "../ui/Panel";
import { Stars } from "../ui/Stars";
import { day } from "./dates";
import { useSending } from "./useSending";

/** What buyers say about a product. The rest of the page works without it. */
export function Reviews({ productId }: { productId: number }) {
    const { token } = useShop();
    const page = Number(useSearchParams()[0].get("page")) || 1;
    const { data, error, retry } = useApi<{ items: Review[]; totalCount: number; page: number; totalPages: number }>(`/products/${productId}/reviews?page=${page}`);
    return (
        <Panel title="Reviews" id="reviews" className="mt-5 px-0! sm:mt-9">
            {token && <Own productId={productId} token={token} />}
            {error && <div className="space-y-3"><p>The reviews could not be loaded.</p><Button type="button" onClick={retry}>Try again</Button></div>}
            {data?.totalCount === 0 && <p className="text-muted">There are no reviews yet.</p>}
            {data && data.items.length > 0 && (
                <ul className="max-w-prose divide-y divide-line">
                    {data.items.map(review => (
                        <li key={review.id} className="py-4 first:pt-0">
                            <Stars value={review.stars} />
                            <p><span className="font-semibold wrap-anywhere">{review.name}</span> <span className="text-sm text-muted">{day(review.writtenAt)}</span></p>
                            {review.text && <p className="mt-1.5 wrap-anywhere whitespace-pre-line">{review.text}</p>}
                        </li>
                    ))}
                </ul>
            )}
            {data && data.totalCount > 0 && <Pager page={data.page} totalPages={data.totalPages} />}
        </Panel>
    );
}

const states = {
    Waiting: "Your review appears here when we have approved it.",
    Approved: "Your review is public.",
    Refused: "We did not approve your review. You can change it.",
};

/** Only for who received the product. Without an answer nothing is offered. */
function Own({ productId, token }: { productId: number; token: Token }) {
    const address = `/account/reviews/${productId}`;
    const { data, retry } = useLoaded(address, useCallback((signal: AbortSignal) => request<MyReview>(address, { token, signal }), [address, token]));
    const { busy, message, send, submit } = useSending();
    const [writing, setWriting] = useState(false);
    const [typed, setTyped] = useState({ stars: "", name: "", text: "" });
    if (!data?.canReview) return null;

    const { review } = data;
    function start() {
        setTyped({ stars: String(review?.stars ?? ""), name: review?.name ?? "", text: review?.text ?? "" });
        setWriting(true);
    }
    const save = submit(async () => {
        await request(address, { method: "PUT", token, body: { ...typed, stars: Number(typed.stars) } });
        setWriting(false);
        retry();
    });
    const remove = () => send(async () => {
        await request(address, { method: "DELETE", token });
        retry();
    });
    const field = (name: keyof typeof typed) => ({
        value: typed[name], onChange: (e: { target: { value: string } }) => setTyped(all => ({ ...all, [name]: e.target.value })),
    });
    return (
        <div className="mb-6 max-w-prose rounded-lg border border-line p-4 sm:p-5">
            {writing ? (
                <form onSubmit={save} className="space-y-4">
                    <FormError message={message()} />
                    <Field as="select" label="Stars" className="max-w-40" {...field("stars")}>
                        <option value="">Choose</option>
                        {[5, 4, 3, 2, 1].map(n => <option key={n} value={n}>{n === 1 ? "1 star" : `${n} stars`}</option>)}
                    </Field>
                    <Field label="Name" help="Everybody can see it. It does not have to be your real name." maxLength={50} {...field("name")} />
                    <Field as="textarea" label="Your review" optional maxLength={2000} {...field("text")} />
                    <div className="flex flex-wrap gap-3">
                        <Button variant="primary" busy={busy}>Send review</Button>
                        <Button type="button" onClick={() => setWriting(false)}>Cancel</Button>
                    </div>
                </form>
            ) : (
                <div className="space-y-3">
                    <FormError message={message()} />
                    <div role="status">{review && <>
                        <Stars value={review.stars} />
                        <p>{states[review.status]}</p>
                    </>}</div>
                    <div className="flex flex-wrap gap-3">
                        <Button type="button" onClick={start}>{review ? "Change your review" : "Write a review"}</Button>
                        {review && <Button type="button" variant="quiet" busy={busy} onClick={remove}>Delete your review</Button>}
                    </div>
                </div>
            )}
        </div>
    );
}
