import { Link } from "react-router";
import type { Banner } from "../api";

/** What the owner wants to be seen: a picture, or a text if there is none. */
export function Banners({ banners }: { banners: Banner[] }) {
    if (banners.length === 0) return null;
    return (
        <ul className="space-y-2.5 sm:space-y-4.5">
            {banners.map(banner => <li key={banner.id}><Target banner={banner} /></li>)}
        </ul>
    );
}

function Target({ banner: { text, url, picture } }: { banner: Banner }) {
    const content = picture
        ? <img src={picture} alt={text ?? "Advertisement"} className="max-h-60 w-full object-contain" />
        : <span className="block px-4 py-3 text-center text-base font-semibold wrap-break-word sm:px-5">{text}</span>;
    const look = "block overflow-hidden rounded-md bg-panel";
    if (!url) return <div className={look}>{content}</div>;
    const link = `${look} text-link underline-offset-4 hover:underline`;
    return url.startsWith("/") ? <Link to={url} className={link}>{content}</Link> : <a href={url} className={link}>{content}</a>;
}
