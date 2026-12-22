// Shows owners a message in the management area as soon as a customer places an order.

const money = new Intl.NumberFormat("en-IE", { style: "currency", currency: "EUR" });

/** The texts of the message about one order. */
export function describe({ orderId, customerName, total }) {
    return { title: `New order ${orderId}`, text: `${customerName}, ${money.format(total)}` };
}

function show(container, order) {
    const { title, text } = describe(order);
    const element = (tag, className, content = "") =>
        Object.assign(document.createElement(tag), { className, textContent: content });

    // The customer typed their own name, so it is only ever inserted as text.
    const toast = element("div", "toast");
    const header = element("div", "toast-header");
    const close = element("button", "btn-close");
    close.type = "button";
    close.ariaLabel = "Close";
    close.dataset.bsDismiss = "toast";
    header.append(element("strong", "me-auto", title), close);
    const body = element("div", "toast-body");
    const link = element("a", "d-block mt-1", "View order");
    link.href = container.dataset.order.replace(/0$/, order.orderId);
    body.append(text, link);
    toast.append(header, body);
    toast.addEventListener("hidden.bs.toast", () => toast.remove());

    container.append(toast);
    new bootstrap.Toast(toast, { autohide: false }).show();
}

function listen(container) {
    const connection = new signalR.HubConnectionBuilder()
        .withUrl(container.dataset.hub)
        // Keeps trying for as long as the page is open.
        .withAutomaticReconnect({ nextRetryDelayInMilliseconds: () => 5000 })
        .build();
    connection.on("OrderPlaced", order => show(container, order));
    connection.start().catch(error => console.warn("No live order notifications:", error.message));
}

const container = typeof document === "undefined" ? null : document.getElementById("order-notifications");
if (container) listen(container);
