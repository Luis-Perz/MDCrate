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

export class ApiError extends Error {
    readonly status: number;
    readonly messages: string[];

    constructor(status: number, messages: string[]) {
        super(messages[0] ?? `Request failed (${status})`);
        this.status = status;
        this.messages = messages;
    }
}

async function readErrors(res: Response): Promise<string[]> {
    const text = await res.text();
    try {
        const body = JSON.parse(text);
        if (Array.isArray(body?.errors)) return body.errors;
        // [ApiController] validation errors: { errors: { Field: ["..."] } }
        if (body?.errors) return Object.values(body.errors).flat() as string[];
        return typeof body === "string" ? [body] : [];
    } catch {
        return text ? [text] : [];
    }
}

export async function request<T>(path:string, options:RequestInit = {}): Promise<T>{
    // Headers must be applied LAST so they are not overwritten by ...options.
    // Every mutating request carries the X-XSRF-TOKEN header (double-submit);
    // GETs skip it — antiforgery only validates cookie-authenticated mutations.
    const method = (options.method ?? "GET").toUpperCase();
    const headers = MUTATING_METHODS.has(method)
        ? withCsrfHeaders(options.headers)
        : { "Content-Type": "application/json", ...(options.headers as Record<string, string> | undefined) };

    // The browser sets the type for uploads itself, with a boundary we can't know.
    if (options.body instanceof FormData && headers instanceof Headers) headers.delete("Content-Type");

    const res = await fetch(path, {
        credentials: "same-origin",
        ...options,
        headers,
    });
    if (!res.ok) throw new ApiError(res.status, await readErrors(res));
    return res.status === 204 ? (undefined as T) : res.json();
}


export const NotesApi = {
    list: (tag?: string, q?: string, signal?: AbortSignal) => {
        const params = new URLSearchParams();
        if (tag) params.set("tag", tag);
        if (q) params.set("q", q);
        const qs = params.toString();
        return request<Note[]>(`/api/notes${qs ? `?${qs}` : ""}`, { signal });
    },
    count: () => request<number>("/api/notes/count"),
    get: (id: number) => request<Note>(`/api/notes/${id}`),
    getContent: (id: number) => request<NoteContent>(`/api/notes/${id}/content`),
    create: (note: { title: string; description?: string; content: string; tags?: string[] }) =>
        request<Note>("/api/notes", { method: "POST", body: JSON.stringify(note) }),
    update: (id: number, note: { title?: string; description?: string; content?: string; tags?: string[] }) =>
        request<void>(`/api/notes/${id}`, { method: "PUT", body: JSON.stringify(note) }),
    remove: (id: number) => request<void>(`/api/notes/${id}`, { method: "DELETE" }),
    tags: () => request<{ id: number; name: string; count: number }[]>("/api/notes/tags"),
};