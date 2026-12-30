import { useEffect } from "react";

/**
 * Sets the browser tab title while a page is mounted.
 * When the component unmounts, the title falls back to the app name
 * (or whatever title was set before this hook).
 */
export function usePageTitle(title: string, fallback = "MDCrate") {
    useEffect(() => {
        const previous = document.title;
        document.title = `${title} · ${fallback}`;
        return () => {
            document.title = previous;
        };
    }, [title, fallback]);
}