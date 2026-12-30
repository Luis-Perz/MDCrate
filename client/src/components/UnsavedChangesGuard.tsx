import { useEffect } from "react";
import { useBlocker } from "react-router";
import ConfirmDialog from "./ConfirmDialog";

/**
 * Asks before the user leaves a page with unsaved text.
 * - Links, buttons and the browser's Back button: shows our own dialog.
 * - Refreshing or closing the tab: the browser shows its own warning.
 */
export default function UnsavedChangesGuard({ dirty }: { dirty: boolean }) {
    const blocker = useBlocker(({ currentLocation, nextLocation }) =>
        dirty && currentLocation.pathname !== nextLocation.pathname);

    useEffect(() => {
        if (!dirty) return;
        const warn = (e: BeforeUnloadEvent) => e.preventDefault();
        window.addEventListener("beforeunload", warn);
        return () => window.removeEventListener("beforeunload", warn);
    }, [dirty]);

    if (blocker.state !== "blocked") return null;

    return (
        <ConfirmDialog
            title="Discard changes?"
            message={<p>You have unsaved changes. If you leave now, they'll be lost.</p>}
            confirmLabel="Discard"
            cancelLabel="Keep editing"
            onConfirm={() => blocker.proceed()}
            onCancel={() => blocker.reset()}
        />
    );
}
