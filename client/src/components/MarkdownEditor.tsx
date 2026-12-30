import { useRef, useState, type ChangeEvent } from "react";
import { ApiError } from "../api/clientNotesApi";
import { IMAGE_TYPES, ImagesApi, MAX_IMAGE_MB } from "../api/imagesApi";

interface MarkdownEditorProps {
    value: string;
    onChange: (value: string) => void;
    rows: number;
    /** Lets the form hold off saving until uploads finish. */
    onUploadingChange: (uploading: boolean) => void;
}

function uploadErrorText(err: unknown): string {
    if (!(err instanceof ApiError)) return "Couldn't reach the server. Try again.";
    if (err.status === 401) return "Your session has ended. Log in again in another tab, then try again.";
    if (err.status === 413) return `Images can be up to ${MAX_IMAGE_MB} MB.`;
    if (err.status === 429) return "Too many images at once. Wait a minute and try again.";
    return err.messages.join(" ") || "Couldn't add the image. Try again.";
}

/** The note text box, with a button that uploads images and links them at the cursor. */
export default function MarkdownEditor({ value, onChange, rows, onUploadingChange }: MarkdownEditorProps) {
    const textRef = useRef<HTMLTextAreaElement>(null);
    const fileRef = useRef<HTMLInputElement>(null);
    // Where to insert. Null until the text box has been used, which means the end.
    const cursorRef = useRef<number | null>(null);
    const [uploading, setUploading] = useState(false);
    const [error, setError] = useState<string | null>(null);

    const rememberCursor = () => {
        cursorRef.current = textRef.current?.selectionEnd ?? null;
    };

    const insert = (markdown: string) => {
        // Read the box itself: the user may have typed during the upload.
        const text = textRef.current?.value ?? value;
        const at = Math.min(cursorRef.current ?? text.length, text.length);
        const before = text.slice(0, at);
        const after = text.slice(at);
        // Leave a blank line around the image so it gets a paragraph of its own.
        const lead = before === "" || before.endsWith("\n\n") ? "" : before.endsWith("\n") ? "\n" : "\n\n";
        const trail = after === "" || after.startsWith("\n\n") ? "" : after.startsWith("\n") ? "\n" : "\n\n";
        onChange(before + lead + markdown + trail + after);
        cursorRef.current = at + lead.length + markdown.length + trail.length;
    };

    const addImages = async (e: ChangeEvent<HTMLInputElement>) => {
        const files = [...(e.target.files ?? [])];
        e.target.value = ""; // so picking the same file again still works
        if (files.length === 0) return;

        setError(null);
        setUploading(true);
        onUploadingChange(true);
        try {
            const links: string[] = [];
            try {
                for (const file of files) {
                    if (file.size > MAX_IMAGE_MB * 1024 * 1024) {
                        setError(`"${file.name}" is too big. Images can be up to ${MAX_IMAGE_MB} MB.`);
                        continue;
                    }
                    const { path } = await ImagesApi.upload(file);
                    const label = file.name.replace(/\.[^.]*$/, "").replace(/[[\]\\]/g, "").trim() || "image";
                    links.push(`![${label}](${path})`);
                }
            } finally {
                // Keep the ones that worked, even if a later one failed.
                if (links.length > 0) insert(links.join("\n\n"));
            }
        } catch (err) {
            console.error("Image upload failed:", err);
            setError(uploadErrorText(err));
        } finally {
            setUploading(false);
            onUploadingChange(false);
        }
    };

    return (
        <div className="markdown-editor">
            <textarea
                ref={textRef}
                placeholder="Write your note in Markdown…"
                value={value}
                onChange={(e) => { onChange(e.target.value); rememberCursor(); }}
                onSelect={rememberCursor}
                onBlur={rememberCursor}
                rows={rows}
                aria-label="Note content"
            />
            <div className="markdown-editor-tools">
                <button
                    type="button"
                    className="add-image-btn"
                    onClick={() => fileRef.current?.click()}
                    disabled={uploading}
                >
                    {uploading ? "Adding…" : "Add image"}
                </button>
                <input
                    ref={fileRef}
                    type="file"
                    accept={IMAGE_TYPES}
                    multiple
                    hidden
                    onChange={addImages}
                    aria-label="Choose images"
                />
                {error && <p className="note-error" role="alert">{error}</p>}
            </div>
        </div>
    );
}
