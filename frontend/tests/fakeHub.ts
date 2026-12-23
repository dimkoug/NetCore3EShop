// Stands in for @microsoft/signalr, which jsdom cannot connect. As strict as the real one: a connection starts only once at a
// time, closing it is reported also when it was the page that closed it, and a failed start is not reported as a close.
import type { OrderPlaced } from "../src/manage/LiveOrders";

type State = "Disconnected" | "Connecting" | "Connected";
interface Options { accessTokenFactory: () => Promise<string>; httpClient: DefaultHttpClient }

/** What the tests do to the server, and what they see of it. */
export const hub = {
    open: [] as HubConnection[],
    /** The access token of every attempt to connect. */
    tokens: [] as string[],
    url: "",
    /** The server cannot be reached, or does not accept the sign-in. */
    down: false, refused: false,
    announce: (order: OrderPlaced) => [...hub.open].forEach(c => c.handlers.forEach(handle => handle(order))),
    /** As when the access token expires. */
    closeAll: () => [...hub.open].forEach(c => c.close()),
    reset() { Object.assign(hub, { open: [], tokens: [], url: "", down: false, refused: false }); },
};

export const LogLevel = { None: 6 };
export const NullLogger = { instance: {} };
export class HttpError extends Error {
    constructor(message: string, readonly statusCode: number) { super(message); }
}
export class DefaultHttpClient {
    async send(_: object): Promise<object> {
        if (hub.down) throw new TypeError("Failed to fetch");
        if (hub.refused) throw new HttpError("Unauthorized", 401);
        return { statusCode: 200 };
    }
}

class HubConnection {
    state: State = "Disconnected";
    handlers: ((order: OrderPlaced) => void)[] = [];
    private closed: (() => void)[] = [];
    constructor(private options: Options) {}

    on(name: string, handle: (order: OrderPlaced) => void) { if (name === "OrderPlaced") this.handlers.push(handle); }
    onclose(handle: () => void) { this.closed.push(handle); }
    async start() {
        if (this.state !== "Disconnected") throw new Error("Cannot start a HubConnection that is not in the 'Disconnected' state.");
        this.state = "Connecting";
        try {
            hub.tokens.push(await this.options.accessTokenFactory());
            await this.options.httpClient.send({});
        } catch {
            // The real one gives the reason only as a text here.
            this.state = "Disconnected";
            throw new Error("Failed to complete negotiation with the server");
        }
        if ((this.state as State) !== "Connecting") throw new Error("The connection was stopped during negotiation.");
        this.state = "Connected";
        hub.open.push(this);
    }
    async stop() { this.close(); }
    close() {
        const wasOpen = this.state === "Connected";
        this.state = "Disconnected";
        hub.open = hub.open.filter(c => c !== this);
        if (wasOpen) this.closed.forEach(tell => tell());
    }
}

export class HubConnectionBuilder {
    private options?: Options;
    withUrl(url: string, options: Options) {
        hub.url = url;
        this.options = options;
        return this;
    }
    configureLogging(_: number) { return this; }
    build() { return new HubConnection(this.options!); }
}
