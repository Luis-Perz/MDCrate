import { useEffect, useState } from "react";
import { useNavigate } from "react-router";
import { authApi } from "../api/authApi";
import { NotesApi } from "../api/clientNotesApi";
import { tagColor } from "../utils/tagColor";
import "../css/sidebar.css";

interface SideBarProps {
    activeTag: string | null;
    onTagClick: (tag: string | null) => void;
    open: boolean;
    onClose: () => void;
    /** Changes whenever notes are created/deleted, to refresh tags & recents. */
    refreshSignal: number;
    /** Search shared with the top bar (mobile drawer shows its own box). */
    search: string;
    onSearchChange: (value: string) => void;
}

export default function SideBar({ activeTag, onTagClick, open, onClose, refreshSignal, search, onSearchChange }: SideBarProps) {
    const navigate = useNavigate();
    const [tags, setTags] = useState<{ name: string; count: number }[]>([]);
    const [noteCount, setNoteCount] = useState(0);

    // Tags and the total note count for the "All notes" row.
    useEffect(() => {
        NotesApi.tags()
            .then((t) => setTags(t.map((tag) => ({ name: tag.name, count: tag.count }))))
            .catch((err) => console.error("Failed to load tags:", err));
        NotesApi.count()
            .then((count) => setNoteCount(count))
            .catch((err) => console.error("Failed to load note count:", err));
    }, [refreshSignal]);

    // Close the drawer with the Escape key while it's open.
    useEffect(() => {
        if (!open) return;
        const onKey = (e: KeyboardEvent) => {
            if (e.key === "Escape") onClose();
        };
        window.addEventListener("keydown", onKey);
        return () => window.removeEventListener("keydown", onKey);
    }, [open, onClose]);

    const logOut = async () => {
        try {
            await authApi.logout();
            navigate("/");
        } catch (err) {
            console.error("Logout failed:", err);
            alert("Couldn't log you out. Check your connection and try again.");
        }
    };

    return (
        <>
            {/* Dimmed backdrop, mobile only; tap to close the drawer. */}
            <div
                className={`sidebar-backdrop ${open ? "open" : ""}`}
                onClick={onClose}
                aria-hidden="true"
            />
            <aside className={`side-bar ${open ? "open" : ""}`}>
                {/* Mobile drawer gets a close row; the brand itself lives in the top bar. */}
                <div className="sidebar-head">
                    <h2 className="sidebar-heading">
                        <img src="/MD.png" alt="" className="sidebar-logo" />
                        MDCrate
                    </h2>
                    <button
                        type="button"
                        className="sidebar-close"
                        onClick={onClose}
                        aria-label="Close menu"
                    >
                        ✕
                    </button>
                </div>

                <section className="tags-container">
                    {/* Mobile drawer search box (the top-bar search stays hidden on phones). */}
                    <div className="sidebar-search">
                        <input
                            type="search"
                            placeholder="Search notes"
                            value={search}
                            onChange={(e) => onSearchChange(e.target.value)}
                            aria-label="Search notes"
                        />
                    </div>

                    <h3 className="sr-only">Tags</h3>
                    <nav className="tags-list">
                        <a
                            href="#"
                            className={`tag-link tag-link-all ${activeTag === null ? "active" : ""}`}
                            onClick={(e) => { e.preventDefault(); onTagClick(null); onClose(); }}
                        >
                            All notes
                            <span className="tag-count">{noteCount}</span>
                        </a>
                        {tags.map((tag) => (
                            <a
                                key={tag.name}
                                href="#"
                                className={`tag-link ${activeTag === tag.name ? "active" : ""}`}
                                style={{ color: tagColor(tag.name) }}
                                onClick={(e) => {
                                    e.preventDefault();
                                    onTagClick(activeTag === tag.name ? null : tag.name);
                                    onClose();
                                }}
                            >
                                {tag.name}
                                <span className="tag-count">{tag.count}</span>
                            </a>
                        ))}
                        {tags.length === 0 && <p className="sidebar-empty">No tags yet</p>}
                    </nav>
                </section>

                <div className="sidebar-footer">
                    <button className="sidebar-settings-link" onClick={() => { navigate("/settings"); onClose(); }}>Settings</button>
                    <button className="logout-link" onClick={logOut}>Log out</button>
                </div>
            </aside>
        </>
    );
}