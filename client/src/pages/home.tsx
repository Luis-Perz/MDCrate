import { useState } from "react";
import SideBar from "../components/SideBar";
import NoteList from "../components/NoteList";
import {usePageTitle} from "../usePageTitle";
import "../css/home.css";

export default function Home() {

    const [search, setSearch] = useState("");
    const [activeTag, setActiveTag] = useState<string | null>(null);
    const [createCounter, setCreateCounter] = useState(0);
    const [sidebarOpen, setSidebarOpen] = useState(false);
    // Bumped when notes change, so the sidebar refreshes its tags/recents.
    const [dataVersion, setDataVersion] = useState(0);

    usePageTitle("Notes");

    return (
        <div className="home-page">
            <header className="home-header">
                {/* Hamburger: only visible on mobile, where the sidebar is a drawer. */}
                <button
                    type="button"
                    className="hamburger-btn"
                    onClick={() => setSidebarOpen(true)}
                    aria-label="Open menu"
                    aria-expanded={sidebarOpen}
                >
                    <span className="hamburger-bar" />
                    <span className="hamburger-bar" />
                    <span className="hamburger-bar" />
                </button>

                {/* Brand lives in the top bar, like the mockup. */}
                <h1 className="home-brand">
                    <img src="/MD.png" alt="" className="home-brand-logo" />
                    MDCrate
                </h1>

                <div className="home-header-controls">
                    <input
                        type="search"
                        className="home-search"
                        placeholder="Search titles and descriptions"
                        value={search}
                        onChange={(e) => setSearch(e.target.value)}
                        aria-label="Search notes"
                    />
                    <button
                        type="button"
                        className="new-note-btn"
                        onClick={() => setCreateCounter((c) => c + 1)}
                    >
                        New note
                    </button>
                </div>
            </header>

            <main className="home-main">
                <SideBar
                    activeTag={activeTag}
                    onTagClick={setActiveTag}
                    open={sidebarOpen}
                    onClose={() => setSidebarOpen(false)}
                    refreshSignal={dataVersion}
                    search={search}
                    onSearchChange={setSearch}
                />
                <NoteList
                    search={search}
                    activeTag={activeTag}
                    createSignal={createCounter}
                    onNotesChanged={() => setDataVersion((v) => v + 1)}
                />
            </main>
        </div>
    );
}