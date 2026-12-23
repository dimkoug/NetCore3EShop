// What the pages of the management area share: requests as the owner, and whether a form has unsaved changes.
import { createContext, use, useCallback, useEffect } from "react";
import { useLoaded, type Options } from "../api";

export interface Item { id: number; [name: string]: unknown }
export interface ItemList { items: Item[]; totalCount: number; page: number; totalPages: number }
/** `lowest` is only there for shop categories: no other is below it, so it can have products. */
export interface Option { id: number; title: string; lowest?: boolean }
export interface Upload { name: string; url: string }

interface Manage {
    signedIn: boolean;
    /** Calls the management API. If the sign-in has ended, it asks for a new one above the page, which stays as it is. */
    send: <T>(path: string, options?: Omit<Options, "token">) => Promise<T>;
    /** Opens the dialog for signing in again, after it was closed. */
    askToSignIn: () => void;
    /** With unsaved changes, leaving the page asks first. */
    setUnsaved: (unsaved: boolean) => void;
}
export const ManageContext = createContext<Manage | null>(null);

export function useManage() {
    const manage = use(ManageContext);
    if (!manage) throw new Error("useManage needs a ManageContext around it");
    return manage;
}

/** Loads something to show, once more after signing in again. `path` is null while there is nothing to load. */
export function useManageApi<T>(path: string | null) {
    const { send, signedIn } = useManage();
    const loaded = useLoaded(path, useCallback((signal: AbortSignal) => send<T>(path!, { signal }), [path, send]));
    const { error, retry } = loaded;
    useEffect(() => {
        if (signedIn && error?.status === 401) retry();
    }, [signedIn, error, retry]);
    return loaded;
}

/** Pictures are saved by the name of the file; those of the demo shop have a whole address. */
export const pictureAddress = (name: string) => name.startsWith("/") ? name : `/uploaded_files/${encodeURIComponent(name)}`;
