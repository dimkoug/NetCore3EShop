import type { ReactNode } from "react";
import { Link, useLocation } from "react-router";
import { useShop } from "../shop";

/** Only leads to pages that exist. In the checkout, like the header, nowhere. */
export function Footer() {
    const { categories, session } = useShop();
    if (useLocation().pathname === "/checkout") return (
        <footer className="bg-header text-on-header-muted"><p className="page-width py-5">Asp Core E-shop</p></footer>
    );
    return (
        <footer className="on-header bg-header text-on-header">
            <div className="page-width grid grid-cols-2 gap-x-6 gap-y-7 px-4! pt-7 pb-9 sm:px-8! md:grid-cols-3 lg:grid-cols-5">
                <Column title="Shop">
                    <FooterLink to="/products">All products</FooterLink>
                    <FooterLink to="/offers">Offers</FooterLink>
                    <FooterLink to="/cart">Your cart</FooterLink>
                </Column>
                {!!categories.data?.length && (
                    <Column title="Departments">
                        {categories.data.slice(0, 6).map(({ id, title }) => <FooterLink key={id} to={`/category/${id}`}>{title}</FooterLink>)}
                    </Column>
                )}
                <Column title="Your account">
                    {session
                        ? <><FooterLink to="/account/orders">Your orders</FooterLink><FooterLink to="/account/wishes">Wish list</FooterLink><FooterLink to="/account">Points and credit</FooterLink></>
                        : <>
                            <FooterLink to="/register">New customer</FooterLink>
                            <FooterLink to="/forgot-password">Forgotten password</FooterLink>
                        </>}
                </Column>
                <Column title="News">
                    <FooterLink to="/blog">Blog</FooterLink>
                    <FooterLink to="/events">Events</FooterLink>
                    <FooterLink to="/press">Press releases</FooterLink>
                </Column>
                <Column title="Ordering">
                    <li className="py-1">With an account or as a guest</li>
                    <li className="py-1">Bank transfer or cash on delivery</li>
                    <FooterLink to="/privacy">Privacy policy</FooterLink>
                </Column>
            </div>
        </footer>
    );
}

function Column({ title, children }: { title: string; children: ReactNode }) {
    return <div className="min-w-0 text-on-header-muted"><h2 className="mb-1 text-[0.9375rem] tracking-normal text-on-header">{title}</h2><ul>{children}</ul></div>;
}

function FooterLink({ to, children }: { to: string; children: ReactNode }) {
    return <li><Link to={to} className="inline-block max-w-full py-1 wrap-break-word underline-offset-4 hover:text-on-header hover:underline">{children}</Link></li>;
}
