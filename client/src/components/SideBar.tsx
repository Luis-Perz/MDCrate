import { useEffect, useState } from "react";
import { useNavigate } from "react-router";
import { authApi } from "../api/authApi";
import { NotesApi, type Note } from "../api/clientNotesApi";
import { tagColor } from "../utils/tagColor";
import "../css/sidebar.css";

interface SideBarProps {
    activeTag: string | null;
    onTagClick: (tag: string | null) => void;
}

export default function SideBar({ activeTag, onTagClick }: SideBarProps) {
    const navigate = useNavigate();
    const [tags, setTags] = useState<string[]>([]);
    const [recent, setRecent] = useState<Note[]>([]);

    useEffect(() => {
        NotesApi.tags()
            .then((t) => setTags(t.map((tag) => tag.name)))
            .catch((err) => console.error("Failed to load tags:", err));

        NotesApi.list()
            .then((notes) => setRecent(notes.slice(0, 5)))
            .catch((err) => console.error("Failed to load recent notes:", err));
    }, []);

    const logOut = () => {
        authApi.logout();
        navigate("/");
    };

    return (
        <aside className="side-bar">
            <section className="tags-container">
                <h3>Tags</h3>
                <nav className="tags-list">
                    <a
                        href="#"
                        className={`tag-link ${activeTag === null ? "active" : ""}`}
                        onClick={(e) => { e.preventDefault(); onTagClick(null); }}
                    >
                        All
                    </a>
                    {tags.map((tag) => (
                        <a
                            key={tag}
                            href="#"
                            className={`tag-link ${activeTag === tag ? "active" : ""}`}
                            style={{ color: tagColor(tag) }}
                            onClick={(e) => { e.preventDefault(); onTagClick(activeTag === tag ? null : tag); }}
                        >
                            {tag}
                        </a>
                    ))}
                    {tags.length === 0 && <p className="sidebar-empty">No tags yet</p>}
                </nav>
            </section>

            <section className="recent-container">
                <h3>Recently Updated</h3>
                <ul className="recent-list">
                    {recent.map((note) => (
                        <li key={note.id}>
                            <button
                                className="recent-item"
                                title={note.title}
                                onClick={() => onTagClick(null)}
                            >
                                <span className="recent-title">{note.title}</span>
                                <span className="recent-date">
                                    {new Date(note.modified).toLocaleDateString()}
                                </span>
                            </button>
                        </li>
                    ))}
                    {recent.length === 0 && <li className="sidebar-empty">Nothing yet</li>}
                </ul>
            </section>

            <div className="sidebar-footer">
                <button className="logout-btn" onClick={logOut}>Log Out</button>
            </div>
        </aside>
    );
}