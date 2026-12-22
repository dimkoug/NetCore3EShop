export function LoadError({ retry }: { retry: () => void }) {
    return (
        <div role="alert" className="mx-auto max-w-md py-12 text-center">
            <h1 className="mb-3">This page could not be loaded</h1>
            <p className="mb-6">The shop did not answer as expected. Your cart is safe.</p>
            <button type="button" className="button-primary" onClick={retry}>Try again</button>
        </div>
    );
}
