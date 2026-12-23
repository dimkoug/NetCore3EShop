/** Five stars, filled as far as the value goes. */
export function Stars({ value, className = "" }: { value: number; className?: string }) {
    return (
        <span role="img" aria-label={`${value} of 5 stars`} className={`relative inline-block leading-none whitespace-nowrap text-control ${className}`}>
            <span aria-hidden="true">★★★★★</span>
            <span aria-hidden="true" className="absolute inset-y-0 left-0 overflow-hidden text-warning" style={{ width: `${value * 20}%` }}>★★★★★</span>
        </span>
    );
}
