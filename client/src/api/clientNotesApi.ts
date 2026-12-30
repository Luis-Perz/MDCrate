import { withCsrfHeaders } from "./csrf";

export interface Note {
    id: number;
    title: string;
    description: string | null;
    created: string;
    modified: string;
    tags: string[];
}

export interface NoteContent extends Note {
    content: string;
}
export interface User {
    username: string;
}

const MUTATING_METHODS = new Set(["POST", "PUT", "PATCH", "DELETE"]);

export async function request<T>(path:string, options:RequestInit = {}): Promise<T>{
    // Headers must be applied LAST so they are not overwritten by ...options.
    // Every mutating request carries the X-XSRF-TOKEN header (double-submit);
    // GETs skip it — antiforgery only validates cookie-authenticated mutations.
    const method = (options.method ?? "GET").toUpperCase();
    const headers = MUTATING_METHODS.has(method)
        ? withCsrfHeaders(options.headers)
        : { "Content-Type": "application/json", ...(options.headers as Record<string, string> | undefined) };

    const res = await fetch(path, {
        credentials: "same-origin",
        ...options,
        headers,
    });
    if (!res.ok) throw new Error(`${res.status} ${res.statusText} on ${path}`);
    return res.status === 204 ? (undefined as T) : res.json();
}


export const NotesApi = {
    list: (tag?: string, q?: string) => {
        const params = new URLSearchParams();
        if (tag) params.set("tag", tag);
        if (q) params.set("q", q);
        const qs = params.toString();
        return request<Note[]>(`/api/notes${qs ? `?${qs}` : ""}`);
    },
    get: (id: number) => request<Note>(`/api/notes/${id}`),
    getContent: (id: number) => request<NoteContent>(`/api/notes/${id}/content`),
    create: (note: { title: string; description?: string; content: string; tags?: string[] }) =>
        request<Note>("/api/notes", { method: "POST", body: JSON.stringify(note) }),
    update: (id: number, note: { title?: string; description?: string; content?: string; tags?: string[] }) =>
        request<void>(`/api/notes/${id}`, { method: "PUT", body: JSON.stringify(note) }),
    remove: (id: number) => request<void>(`/api/notes/${id}`, { method: "DELETE" }),
    tags: () => request<{ id: number; name: string; count: number }[]>("/api/notes/tags"),
};