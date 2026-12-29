import { useCallback, useEffect, useState, type FormEvent } from "react";
import { NotesApi, type Note } from "../api/clientNotesApi";
import { tagColor } from "../utils/tagColor";
import "../css/note-list.css";

interface NoteListProps {
    search: string;
    activeTag: string | null;
    createSignal: number;
}

export default function NoteList({ search, activeTag, createSignal }: NoteListProps) {
    const [notes, setNotes] = useState<Note[]>([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);

    const [showCreate, setShowCreate] = useState(false);
    const [title, setTitle] = useState("");
    const [description, setDescription] = useState("");
    const [tags, setTags] = useState("");
    const [content, setContent] = useState("");
    const [saving, setSaving] = useState(false);

    const loadNotes = useCallback(() => {
        setLoading(true);
        NotesApi.list(activeTag ?? undefined, search || undefined)
            .then((data) => {
                setNotes(data);
                setError(null);
            })
            .catch((err) => setError(String(err)))
            .finally(() => setLoading(false));
    }, [activeTag, search]);

    useEffect(() => {
        loadNotes();
    }, [loadNotes]);

    useEffect(() => {
        if (createSignal > 0) setShowCreate(true);
    }, [createSignal]);

    const createNote = async (e: FormEvent) => {
        e.preventDefault();
        setSaving(true);
        try {
            await NotesApi.create({
                title,
                description: description || undefined,
                content,
                tags: tags.split(",").map((t) => t.trim()).filter(Boolean),
            });
            setShowCreate(false);
            setTitle("");
            setDescription("");
            setTags("");
            setContent("");
            loadNotes();
        } catch (err) {
            console.error("Create failed:", err);
            setError("Failed to create note.");
        } finally {
            setSaving(false);
        }
    };

    const deleteNote = async (id: number) => {
        if (!confirm("Delete this note? This cannot be undone.")) return;
        try {
            await NotesApi.remove(id);
            setNotes((prev) => prev.filter((n) => n.id !== id));
        } catch (err) {
            console.error("Delete failed:", err);
            setError("Failed to delete note.");
        }
    };

    if (loading) return <p className="note-status">Loading…</p>;
    if (error) return <p className="note-status note-error">Failed to load notes: {error}</p>;

    return (
        <section className="note-list">
            {showCreate && (
                <form className="create-note-form" onSubmit={createNote}>
                    <input
                        type="text"
                        placeholder="Title"
                        value={title}
                        onChange={(e) => setTitle(e.target.value)}
                        required
                        maxLength={256}
                        aria-label="Note title"
                    />
                    <input
                        type="text"
                        placeholder="Description (optional)"
                        value={description}
                        onChange={(e) => setDescription(e.target.value)}
                        maxLength={2048}
                        aria-label="Note description"
                    />
                    <input
                        type="text"
                        placeholder="Tags, comma separated (e.g. work, ideas)"
                        value={tags}
                        onChange={(e) => setTags(e.target.value)}
                        aria-label="Note tags"
                    />
                    <textarea
                        placeholder="Write your note in Markdown…"
                        value={content}
                        onChange={(e) => setContent(e.target.value)}
                        rows={6}
                        aria-label="Note content"
                    />
                    <div className="create-note-actions">
                        <button type="submit" disabled={saving}>
                            {saving ? "Saving…" : "Create note"}
                        </button>
                        <button type="button" className="cancel-btn" onClick={() => setShowCreate(false)}>
                            Cancel
                        </button>
                    </div>
                </form>
            )}

            {notes.length === 0 ? (
                <p className="note-status">
                    {search || activeTag
                        ? "No notes match your filters."
                        : "No notes yet — create your first one!"}
                </p>
            ) : (
                <ul className="note-cards">
                    {notes.map((note) => (
                        <li key={note.id} className="note-card">
                            <div className="note-card-header">
                                <h2 className="note-title">{note.title}</h2>
                                <button
                                    className="note-delete"
                                    onClick={() => deleteNote(note.id)}
                                    aria-label={`Delete ${note.title}`}
                                    title="Delete note"
                                >
                                    ✕
                                </button>
                            </div>
                            {note.description && (
                                <p className="note-description">{note.description}</p>
                            )}
                            <div className="note-card-footer">
                                <div className="note-tags">
                                    {note.tags.map((tag) => (
                                        <span key={tag} className="note-tag" style={{ color: tagColor(tag) }}>{tag}</span>
                                    ))}
                                </div>
                                <span className="note-date">
                                    {new Date(note.modified).toLocaleString()}
                                </span>
                            </div>
                        </li>
                    ))}
                </ul>
            )}
        </section>
    );
}