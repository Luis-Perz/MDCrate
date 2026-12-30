import { useEffect, useRef, type ReactNode } from "react";

interface ConfirmDialogProps {
    title: string;
    message: ReactNode;
    confirmLabel?: string;
    cancelLabel?: string;
    /** Shown on the confirm button while busy. */
    busyLabel?: string;
    /** True while the action is running, so buttons can be disabled. */
    busy?: boolean;
    onConfirm: () => void;
    onCancel: () => void;
}

/**
 * Accessible confirmation dialog replacing the browser's confirm().
 * Renders with the native <dialog> element: top-layer stacking, Escape
 * to cancel, and a backdrop click that reports itself so the parent can close.
 */
export default function ConfirmDialog({
    title,
    message,
    confirmLabel = "Delete",
    cancelLabel = "Cancel",
    busyLabel = "Deleting…",
    busy = false,
    onConfirm,
    onCancel,
}: ConfirmDialogProps) {
    const dialogRef = useRef<HTMLDialogElement>(null);
    const cancelRef = useRef<HTMLButtonElement>(null);

    useEffect(() => {
        const dialog = dialogRef.current;
        if (!dialog) return;
        dialog.showModal();
        cancelRef.current?.focus();
        return () => dialog.close();
    }, []);

    // <dialog> fires 'cancel' on Escape; route it through onCancel so
    // state stays in sync instead of the dialog closing behind our back.
    const handleCancel = (e: React.SyntheticEvent) => {
        e.preventDefault();
        onCancel();
    };

    return (
        <dialog
            ref={dialogRef}
            className="confirm-dialog"
            aria-labelledby="confirm-dialog-title"
            onCancel={handleCancel}
            onClick={(e) => {
                // Clicks on the backdrop target the dialog element itself.
                if (e.target === dialogRef.current) onCancel();
            }}
        >
            <h2 id="confirm-dialog-title" className="confirm-dialog-title">{title}</h2>
            <div className="confirm-dialog-message">{message}</div>
            <div className="confirm-dialog-actions">
                <button
                    type="button"
                    className="cancel-btn"
                    onClick={onCancel}
                    disabled={busy}
                    ref={cancelRef}
                >
                    {cancelLabel}
                </button>
                <button
                    type="button"
                    className="confirm-dialog-danger"
                    onClick={onConfirm}
                    disabled={busy}
                >
                    {busy ? busyLabel : confirmLabel}
                </button>
            </div>
        </dialog>
    );
}