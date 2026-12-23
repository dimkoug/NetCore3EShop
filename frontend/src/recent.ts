// The products that were looked at last. Only this browser knows them: they are nobody else's business.
const key = "recent";
const most = 12;

export function recent(): number[] {
    try {
        const ids: unknown = JSON.parse(localStorage.getItem(key) ?? "[]");
        return Array.isArray(ids) ? ids.filter(Number.isInteger).slice(0, most) : [];
    } catch {
        return [];
    }
}

export const remember = (id: number) =>
    localStorage.setItem(key, JSON.stringify([id, ...recent().filter(other => other !== id)].slice(0, most)));

export const forgetRecent = () => localStorage.removeItem(key);
