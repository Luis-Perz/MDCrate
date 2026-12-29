import { useState } from "react";
import SideBar from "../components/SideBar";
import NoteList from "../components/NoteList";
import "../css/home.css";

export default function Home() {

    const [search, setSearch] = useState("");
    const [activeTag, setActiveTag] = useState<string | null>(null);
    const [createCounter, setCreateCounter] = useState(0);

    return (
        <div className="home-page">
            <header className="home-header">
                <h1 className="home-title">
                    <img src="/MD.png" alt="" className="home-logo" />
                    MDCrate
                </h1>

                <div className="home-header-controls">
                    <input
                        type="search"
                        className="home-search"
                        placeholder="Search notes…"
                        value={search}
                        onChange={(e) => setSearch(e.target.value)}
                        aria-label="Search notes"
                    />
                    <button
                        type="button"
                        className="new-note-btn"
                        onClick={() => setCreateCounter((c) => c + 1)}
                    >
                        + New note
                    </button>
                </div>
            </header>

            <main className="home-main">
                <SideBar activeTag={activeTag} onTagClick={setActiveTag} />
                <NoteList search={search} activeTag={activeTag} createSignal={createCounter} />
            </main>
        </div>
    );
}