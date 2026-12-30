import { useCallback, useEffect, useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router";
import { NotesApi, ApiError, type Note } from "../api/clientNotesApi";
import ConfirmDialog from "./ConfirmDialog";
import UnsavedChangesGuard from "./UnsavedChangesGuard";
import { tagColor } from "../utils/tagColor";
import { groupByDate, listDate } from "../utils/dateGroups";
import "../css/note-list.css";

interface NoteListProps {
    search: string;
    activeTag: string | null;
    createSignal: number;
    /** Tells the page that notes changed, so the sidebar can refresh. */
    onNotesChanged: () => void;
}

export default function NoteList({ search, activeTag, createSignal, onNotesChanged }: NoteListProps) {
    const navigate = useNavigate();
    const [notes, setNotes] = useState<Note[]>([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [formError, setFormError] = useState<string | null>(null);
    const [deleteError, setDeleteError] = useState<string | null>(null);

    const [showCreate, setShowCreate] = useState(false);
    const [title, setTitle] = useState("");
    const [description, setDescription] = useState("");
    const [tags, setTags] = useState("");
    const [content, setContent] = useState("");
    const [saving, setSaving] = useState(false);

    // Note pending deletion, shown in the confirm dialog.
    const [pendingDelete, setPendingDelete] = useState<Note | null>(null);
    const [deleting, setDeleting] = useState(false);

    // Wait for typing to pause before hitting the API, so each keystroke
    // doesn't fire its own request.
    const [debouncedSearch, setDebouncedSearch] = useState(search);
    useEffect(() => {
        const timer = setTimeout(() => setDebouncedSearch(search), 300);
        return () => clearTimeout(timer);
    }, [search]);

    const loadNotes = useCallback((signal?: AbortSignal) => {
        setLoading(true);
        NotesApi.list(activeTag ?? undefined, debouncedSearch || undefined, signal)
            .then((data) => {
                if (signal?.aborted) return;
                setNotes(data);
                setError(null);
            })
            .catch((err) => {
                if (signal?.aborted) return;
                if (!(err instanceof ApiError)) setError("the server could not be reached");
                else if (err.status === 401) setError("your session has ended. Log in again.");
                else setError(err.messages.join(" ") || `the server returned an error (${err.status})`);
            })
            .finally(() => {
                if (!signal?.aborted) setLoading(false);
            });
    }, [activeTag, debouncedSearch]);

    useEffect(() => {
        const controller = new AbortController();
        loadNotes(controller.signal);
        return () => controller.abort();
    }, [loadNotes]);

    useEffect(() => {
        if (createSignal > 0) setShowCreate(true);
    }, [createSignal]);

    const createNote = async (e: FormEvent) => {
        e.preventDefault();
        setSaving(true);
        setFormError(null);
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
            onNotesChanged();
        } catch (err) {
            console.error("Create failed:", err);
            setFormError(err instanceof ApiError && err.status === 401
                ? "Your session has ended. Log in again in another tab, then save. Your text is still here."
                : "Couldn't save the note. Your text is still here, so try again.");
        } finally {
            setSaving(false);
        }
    };

    const deleteNote = async () => {
        if (!pendingDelete) return;
        setDeleting(true);
        setDeleteError(null);
        try {
            await NotesApi.remove(pendingDelete.id);
            setNotes((prev) => prev.filter((n) => n.id !== pendingDelete.id));
            setPendingDelete(null);
            onNotesChanged();
        } catch (err) {
            console.error("Delete failed:", err);
            setDeleteError("Couldn't delete the note. Try again.");
            setPendingDelete(null);
        } finally {
            setDeleting(false);
        }
    };

    if (loading) return <p className="note-status">Loading…</p>;
    if (error) return <p className="note-status note-error">Failed to load notes: {error}</p>;

    const groups = groupByDate(notes, (n) => new Date(n.modified));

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
                    {formError && <p className="note-error" role="alert">{formError}</p>}
                    <div className="create-note-actions">
                        <button type="submit" disabled={saving}>
                            {saving ? "Saving…" : "Create note"}
                        </button>
                        <button type="button" className="cancel-btn" onClick={() => { setShowCreate(false); setFormError(null); }}>
                            Cancel
                        </button>
                    </div>
                </form>
            )}

            {deleteError && <p className="note-error" role="alert">{deleteError}</p>}

            {notes.length === 0 ? (
                <p className="note-status">
                    {search || activeTag
                        ? "No notes match your filters."
                        : "No notes yet — create your first one!"}
                </p>
            ) : (
                groups.map((group) => (
                    <div key={group.label} className="note-group">
                        <h3 className="note-group-label">{group.label}</h3>
                        <ul className="note-rows">
                            {group.items.map((note) => (
                                <li key={note.id} className="note-row" onClick={() => navigate(`/notes/${note.id}`)}>
                                    <div className="note-row-main">
                                        <h2 className="note-title">
                                            <Link to={`/notes/${note.id}`} onClick={(e) => e.stopPropagation()}>{note.title}</Link>
                                        </h2>
                                        {note.description && (
                                            <p className="note-description">{note.description}</p>
                                        )}
                                    </div>
                                    <div className="note-row-side">
                                        <div className="note-tags">
                                            {note.tags.map((tag) => (
                                                <span key={tag} className="note-tag" style={{ color: tagColor(tag) }}>{tag}</span>
                                            ))}
                                        </div>
                                        <span className="note-date">{listDate(note.modified)}</span>
                                    </div>
                                    <button
                                        className="note-delete"
                                        onClick={(e) => { e.stopPropagation(); setPendingDelete(note); }}
                                        aria-label={`Delete ${note.title}`}
                                        title="Delete note"
                                    >
                                        <svg width="15" height="15" viewBox="0 0 24 24" fill="none"
                                            stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                                            <path d="M3 6h18" />
                                            <path d="M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" />
                                            <path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6" />
                                            <path d="M10 11v6" />
                                            <path d="M14 11v6" />
                                        </svg>
                                    </button>
                                </li>
                            ))}
                        </ul>
                    </div>
                ))
            )}

            <UnsavedChangesGuard dirty={showCreate && [title, description, tags, content].some((v) => v.trim() !== "")} />

            {pendingDelete && (
                <ConfirmDialog
                    title="Delete note"
                    message={
                        <>
                            <p>
                                Delete <strong>&ldquo;{pendingDelete.title}&rdquo;</strong>? This cannot be undone.
                            </p>
                        </>
                    }
                    confirmLabel="Delete note"
                    busy={deleting}
                    onConfirm={deleteNote}
                    onCancel={() => { if (!deleting) setPendingDelete(null); }}
                />
            )}
        </section>
    );
}