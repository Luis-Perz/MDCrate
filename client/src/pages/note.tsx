import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { useNavigate, useParams } from "react-router";
import { marked, type Token } from "marked";
import DOMPurify from "dompurify";
import { NotesApi, ApiError, type NoteContent } from "../api/clientNotesApi";
import ConfirmDialog from "../components/ConfirmDialog";
import MarkdownEditor from "../components/MarkdownEditor";
import UnsavedChangesGuard from "../components/UnsavedChangesGuard";
import { tagColor } from "../utils/tagColor";
import { usePageTitle } from "../usePageTitle";
import "../css/note.css";

// Notes link to uploaded images as images/<name>. The app serves them from /api/images.
const pointToUploads = (token: Token) => {
    if (token.type === "image" && /^images\/[0-9a-f]{16}\.(jpg|png|gif|webp)$/.test(token.href)) {
        token.href = `/api/${token.href}`;
    }
};

export default function NotePage() {
    const { id } = useParams();
    const noteId = Number(id);
    const navigate = useNavigate();

    const [note, setNote] = useState<NoteContent | null>(null);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);

    // Edit mode state
    const [editing, setEditing] = useState(false);
    const [title, setTitle] = useState("");
    const [description, setDescription] = useState("");
    const [tags, setTags] = useState("");
    const [content, setContent] = useState("");
    const [saving, setSaving] = useState(false);
    const [uploading, setUploading] = useState(false);
    const [confirmDiscard, setConfirmDiscard] = useState(false);

    const dirty = editing && note !== null && (
        title !== note.title ||
        description !== (note.description ?? "") ||
        tags !== note.tags.join(", ") ||
        content !== note.content
    );

    const loadNote = useCallback(() => {
        setLoading(true);
        NotesApi.getContent(noteId)
            .then((data) => {
                setNote(data);
                setError(null);
            })
            .catch((err) => {
                console.error("Failed to load note:", err);
                setError(String(err));
            })
            .finally(() => setLoading(false));
    }, [noteId]);

    useEffect(() => {
        loadNote();
    }, [loadNote]);

    const startEditing = () => {
        if (!note) return;
        setTitle(note.title);
        setDescription(note.description ?? "");
        setTags(note.tags.join(", "));
        setContent(note.content);
        setError(null);
        setEditing(true);
    };

    const stopEditing = () => {
        setConfirmDiscard(false);
        setError(null);
        setEditing(false);
    };

    const renderedMarkdown = useMemo(() => {
        if (!note?.content) return "";
        const rawHtml = marked.parse(note.content, { async: false, walkTokens: pointToUploads });
        return DOMPurify.sanitize(rawHtml, { USE_PROFILES: { html: true } });
    }, [note?.content]);

    // Tab title follows the note: the live edit title, else the loaded note's title.
    usePageTitle(editing ? (title.trim() || "Editing note") : (note?.title ?? "Note"), "MDCrate");

    const saveNote = async (e: FormEvent) => {
        e.preventDefault();
        setSaving(true);
        try {
            await NotesApi.update(noteId, {
                title,
                description,
                content,
                tags: tags.split(",").map((t) => t.trim()).filter(Boolean),
            });
            setEditing(false);
            loadNote();
        } catch (err) {
            console.error("Save failed:", err);
            setError(err instanceof ApiError && err.status === 401
                ? "Your session has ended. Log in again in another tab, then save. Your text is still here."
                : "Couldn't save the note. Your text is still here, so try again.");
        } finally {
            setSaving(false);
        }
    };

    if (loading) return <p className="note-status note-page-status">Loading…</p>;
    if (error && !note) {
        return (
            <div className="note-page">
                <div className="note-page-inner">
                    <p className="note-status note-error">Failed to load note: {error}</p>
                    <button type="button" className="cancel-btn" onClick={() => navigate("/home")}>
                        ← Back to notes
                    </button>
                </div>
            </div>
        );
    }
    if (!note) return null;

    return (
        <div className="note-page">
            <header className="note-page-header">
                <button
                    type="button"
                    className="back-btn"
                    onClick={() => navigate("/home")}
                    aria-label="Back to notes"
                >
                    ← All notes
                </button>
                <h1 className="note-page-title">
                    <img src="/MD.png" alt="" className="note-page-logo" />
                    <span className="note-page-title-text">{editing ? "Editing note" : note.title}</span>
                </h1>
                {/* Spacer balances the back button so the title stays centered. */}
                <div className="note-page-header-spacer" aria-hidden="true" />
            </header>

            <main className="note-page-inner">
                {error && <p className="note-status note-error">{error}</p>}

                {editing ? (
                    <form className="create-note-form" onSubmit={saveNote}>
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
                        <MarkdownEditor value={content} onChange={setContent} rows={16} onUploadingChange={setUploading} />
                        <div className="create-note-actions">
                            <button type="submit" disabled={saving || uploading}>
                                {saving ? "Saving…" : "Save changes"}
                            </button>
                            <button type="button" className="cancel-btn" onClick={() => (dirty ? setConfirmDiscard(true) : stopEditing())}>
                                Cancel
                            </button>
                        </div>
                    </form>
                ) : (
                        <div className="note-view">
                            <div className="note-view-header">
                                <div>
                                    <h2 className="note-view-title">{note.title}</h2>
                                    {note.description && (
                                        <p className="note-description">{note.description}</p>
                                    )}
                                </div>
                                <button
                                    type="button"
                                    className="edit-btn"
                                    onClick={startEditing}
                                >
                                    ✎ Edit
                                </button>
                            </div>

                            <div className="note-view-meta">
                                <div className="note-tags">
                                    {note.tags.map((tag) => (
                                        <span key={tag} className="note-tag" style={{ color: tagColor(tag) }}>{tag}</span>
                                    ))}
                                </div>
                                <span className="note-date">
                                    Created {new Date(note.created).toLocaleString()}
                                </span>
                                <span className="note-date">
                                    Modified {new Date(note.modified).toLocaleString()}
                                </span>
                            </div>

                            {renderedMarkdown ? (
                                <div className="note-content" dangerouslySetInnerHTML={{ __html: renderedMarkdown }} />
                            ) : (
                                <p className="note-status">This note is empty.</p>
                            )}
                        </div>
                )}
            </main>

            <UnsavedChangesGuard dirty={dirty} />
            {confirmDiscard && (
                <ConfirmDialog
                    title="Discard changes?"
                    message={<p>Your changes to this note haven't been saved.</p>}
                    confirmLabel="Discard"
                    cancelLabel="Keep editing"
                    onConfirm={stopEditing}
                    onCancel={() => setConfirmDiscard(false)}
                />
            )}
        </div>
    );
}