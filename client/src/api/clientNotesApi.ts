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

export async function request<T>(path:string, options:RequestInit = {}): Promise<T>{
    const res = await fetch(path, {
        credentials: "same-origin",
        headers: { "Content-Type": "application/json", ...options.headers },
        ...options,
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
    tags: () => request<{ id: number; name: string }[]>("/api/tags"),
};