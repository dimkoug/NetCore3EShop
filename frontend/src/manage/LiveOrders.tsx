import { DefaultHttpClient, HttpError, HubConnectionBuilder, LogLevel, NullLogger, type HttpRequest } from "@microsoft/signalr";
import { useEffect, useRef, useState } from "react";
import { useLocation } from "react-router";
import { money, type Token } from "../api";
import { Button, TextLink } from "../ui/Button";

export interface OrderPlaced { orderId: number; customerName: string; total: number }

/** The connection itself only says in a text why it failed. Trying again with a refused sign-in would never end. */
class OwnerHttpClient extends DefaultHttpClient {
    constructor(private readonly onRefused: () => void) { super(NullLogger.instance); }
    override async send(request: HttpRequest) {
        try {
            return await super.send(request);
        } catch (error) {
            if (error instanceof HttpError && error.statusCode === 401) this.onRefused();
            throw error;
        }
    }
}

const longestPause = 30_000;

/**
 * Shows a message on every page of the management area as soon as a customer has ordered. Orders placed while there is no
 * connection are not announced later; the list of orders has them.
 */
export function LiveOrders({ token, onRefused }: { token?: Token; onRefused: (used: Token) => void }) {
    const [orders, setOrders] = useState<OrderPlaced[]>([]);
    // Also those whose message is closed.
    const announced = useRef(new Set<number>());
    const { pathname } = useLocation();

    useEffect(() => {
        if (!token) return;
        let over = false, failures = 0, timer: ReturnType<typeof setTimeout> | undefined;
        const connection = new HubConnectionBuilder()
            .withUrl("/api/hubs/orders", { accessTokenFactory: token, httpClient: new OwnerHttpClient(() => onRefused(token)) })
            // Its messages can contain the address, and with it the token.
            .configureLogging(LogLevel.None)
            .build();
        connection.on("OrderPlaced", (order: OrderPlaced) => {
            if (over || announced.current.has(order.orderId)) return;
            announced.current.add(order.orderId);
            setOrders(all => [order, ...all]);
        });

        // Not SignalR's own way to connect again: that does not cover the first attempt, nor every way in which the hub closes
        // the connection when the access token expires. `token` renews the token before each attempt if it has to.
        async function connect() {
            try {
                await connection.start();
                failures = 0;
            } catch {
                connectLater();
            }
        }
        function connectLater() {
            if (!over) timer = setTimeout(connect, Math.min(1000 * 2 ** failures++, longestPause));
        }
        connection.onclose(connectLater);
        void connect();
        return () => {
            over = true;
            clearTimeout(timer);
            void connection.stop();
        };
    }, [token, onRefused]);

    // Whoever opens the order has got the message.
    useEffect(() => setOrders(all => all.filter(o => pathname !== `/manage/orders/${o.orderId}`)), [pathname]);

    return (
        // Always on the page: screen readers only announce changes inside an existing element.
        <div role="status" className={`fixed inset-x-2.5 bottom-2.5 z-20 max-h-[50dvh] divide-y divide-line overflow-y-auto rounded-md bg-panel sm:left-auto sm:right-5 sm:bottom-5 sm:w-80 ${orders.length ? "border border-control shadow-over" : ""}`}>
            {orders.map(({ orderId, customerName, total }) => (
                <div key={orderId} className="px-4 py-3">
                    <p className="font-bold">New order {orderId}</p>
                    <p className="wrap-anywhere">{`${customerName}, ${money(total)}`}</p>
                    <div className="mt-1 flex items-center justify-between gap-4">
                        <TextLink alone to={`/manage/orders/${orderId}`}>View order {orderId}</TextLink>
                        <Button type="button" variant="quiet" aria-label={`Close the message about order ${orderId}`}
                            onClick={() => setOrders(all => all.filter(o => o.orderId !== orderId))}>Close</Button>
                    </div>
                </div>
            ))}
        </div>
    );
}
