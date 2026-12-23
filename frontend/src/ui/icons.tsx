import type { ReactNode } from "react";

/** Drawn as large as `className` says, in the colour of the text. Never the only name of something. */
function Icon({ className = "size-5.5", children }: { className?: string; children: ReactNode }) {
    return (
        <svg viewBox="0 0 24 24" aria-hidden="true"
            className={`shrink-0 fill-none stroke-current stroke-[1.9] [stroke-linecap:round] [stroke-linejoin:round] ${className}`}>{children}</svg>
    );
}

type IconProps = { className?: string };
export const SearchIcon = (props: IconProps) => <Icon {...props}><circle cx="11" cy="11" r="7" /><path d="m20 20-4-4" /></Icon>;
export const CartIcon = (props: IconProps) =>
    <Icon {...props}><path d="M3 4h3l2.4 11h10l2.1-8H7" /><circle cx="10" cy="19.5" r="1.3" /><circle cx="17" cy="19.5" r="1.3" /></Icon>;
export const MenuIcon = (props: IconProps) => <Icon {...props}><path d="M4 7h16M4 12h16M4 17h16" /></Icon>;
export const UpIcon = (props: IconProps) => <Icon {...props}><path d="m7 14 5-5 5 5" /></Icon>;
export const GripIcon = (props: IconProps) => <Icon {...props}><path d="M9 6h.01M15 6h.01M9 12h.01M15 12h.01M9 18h.01M15 18h.01" /></Icon>;
export const DownIcon = (props: IconProps) => <Icon {...props}><path d="m7 10 5 5 5-5" /></Icon>;
export const BackIcon = (props: IconProps) => <Icon {...props}><path d="m14.5 6-6 6 6 6" /></Icon>;
export const OnIcon = (props: IconProps) => <Icon {...props}><path d="m9.5 6 6 6-6 6" /></Icon>;
export const CheckIcon = (props: IconProps) => <Icon {...props}><path d="m5 12.500 4.500 4.500L19 7.500" /></Icon>;
