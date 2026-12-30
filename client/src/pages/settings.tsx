import {useEffect, useState, type FormEvent} from "react";
import {useNavigate} from "react-router";
import {authApi} from "../api/authApi";
import {ApiError} from "../api/clientNotesApi";
import {usePageTitle} from "../usePageTitle";
import "../css/settings.css";

const PASSWORD_RULES = "At least 10 characters, with an uppercase letter, a lowercase letter and a number.";

// The server's own explanation when it sent one, otherwise the fallback.
const errorText = (err: unknown, fallback: string) =>
    err instanceof ApiError && err.messages.length > 0 ? err.messages.join(" ") : fallback;

interface UserInfo {
    username: string;
    isAdmin: boolean;
}

export default function Settings() {
    const navigate = useNavigate();
    const [me, setMe] = useState<UserInfo | null>(null);

    usePageTitle("Settings");

    // Change own password
    const [currentPassword, setCurrentPassword] = useState("");
    const [newPassword, setNewPassword] = useState("");
    const [confirmPassword, setConfirmPassword] = useState("");
    const [pwError, setPwError] = useState<string | null>(null);
    const [pwMessage, setPwMessage] = useState<string | null>(null);
    const [pwBusy, setPwBusy] = useState(false);

    // Admin: user list + reset
    const [users, setUsers] = useState<string[]>([]);
    const [usersError, setUsersError] = useState<string | null>(null);
    const [resetTarget, setResetTarget] = useState<string | null>(null);
    const [resetPassword, setResetPassword] = useState("");
    const [resetError, setResetError] = useState<string | null>(null);
    const [resetMessage, setResetMessage] = useState<string | null>(null);
    const [resetBusy, setResetBusy] = useState(false);

    useEffect(() => {
        authApi.me()
            .then(setMe)
            .catch(() => navigate("/"));
    }, [navigate]);

    useEffect(() => {
        if (!me?.isAdmin) return;
        authApi.users()
            .then((list) => setUsers(list.map((u) => u.username)))
            .catch((err) => {
                console.error("Failed to load users:", err);
                setUsersError("Could not load the user list.");
            });
    }, [me]);

    const changeOwnPassword = async (e: FormEvent) => {
        e.preventDefault();
        setPwError(null);
        setPwMessage(null);

        if (newPassword !== confirmPassword) {
            setPwError("New password and confirmation do not match.");
            return;
        }

        setPwBusy(true);
        try {
            const res = await authApi.changePassword(currentPassword, newPassword);
            setPwMessage(res.message ?? "Password changed.");
            setCurrentPassword("");
            setNewPassword("");
            setConfirmPassword("");
        } catch (err) {
            console.error("Change password failed:", err);
            setPwError(errorText(err, "Could not change your password. Try again."));
        } finally {
            setPwBusy(false);
        }
    };

    const startReset = (username: string) => {
        setResetTarget(username);
        setResetPassword("");
        setResetError(null);
        setResetMessage(null);
    };

    const submitReset = async (e: FormEvent) => {
        e.preventDefault();
        if (!resetTarget) return;
        setResetError(null);
        setResetBusy(true);
        try {
            const res = await authApi.resetPassword(resetTarget, resetPassword);
            setResetMessage(res.message ?? "Password reset.");
            setResetTarget(null);
            setResetPassword("");
        } catch (err) {
            console.error("Reset failed:", err);
            setResetError(errorText(err, "Could not reset the password. Try again."));
        } finally {
            setResetBusy(false);
        }
    };

    if (!me) return <p className="settings-loading">Loading ...</p>;

    return (
        <div className="settings-page">
            <header className="settings-header">
                <button type="button" className="back-btn" onClick={() => navigate("/home")}>
                    ← Back
                </button>
                <h1>Settings</h1>
            </header>

            <main className="settings-main">
                {/* --- Change own password (all users) --- */}
                <section className="settings-card">
                    <h2>Change password</h2>
                    <p className="settings-hint">Signed in as <strong>{me.username}</strong></p>

                    <form className="settings-form" onSubmit={changeOwnPassword}>
                        <label>
                            Current password
                            <input
                                type="password"
                                value={currentPassword}
                                onChange={(e) => setCurrentPassword(e.target.value)}
                                autoComplete="current-password"
                                required
                            />
                        </label>
                        <label>
                            New password
                            <input
                                type="password"
                                value={newPassword}
                                onChange={(e) => setNewPassword(e.target.value)}
                                autoComplete="new-password"
                                minLength={10}
                                required
                            />
                        </label>
                        <label>
                            Confirm new password
                            <input
                                type="password"
                                value={confirmPassword}
                                onChange={(e) => setConfirmPassword(e.target.value)}
                                autoComplete="new-password"
                                minLength={10}
                                required
                            />
                        </label>

                        <p className="settings-hint">{PASSWORD_RULES}</p>
                        {pwError && <p className="error">{pwError}</p>}
                        {pwMessage && <p className="success">{pwMessage}</p>}

                        <button type="submit" className="settings-btn" disabled={pwBusy}>
                            {pwBusy ? "Changing…" : "Change password"}
                        </button>
                    </form>
                </section>

                {/* --- Admin: manage other accounts --- */}
                {me.isAdmin && (
                    <section className="settings-card">
                        <h2>User accounts</h2>
                        <p className="settings-hint">
                            Reset the password for any account except the admin. {PASSWORD_RULES}
                        </p>

                        {usersError && <p className="error">{usersError}</p>}

                        <ul className="user-list">
                            {users.length === 0 && !usersError && (
                                <li className="settings-empty">No other accounts yet.</li>
                            )}
                            {users.map((username) => (
                                <li key={username} className="user-row">
                                    <span className="user-name">{username}</span>
                                    {resetTarget === username ? (
                                        <form className="reset-form" onSubmit={submitReset}>
                                            <input
                                                type="password"
                                                value={resetPassword}
                                                onChange={(e) => setResetPassword(e.target.value)}
                                                placeholder="New password (min 10 chars)"
                                                minLength={10}
                                                autoFocus
                                                required
                                            />
                                            <button type="submit" className="settings-btn" disabled={resetBusy}>
                                                {resetBusy ? "Saving…" : "Set password"}
                                            </button>
                                            <button
                                                type="button"
                                                className="cancel-btn"
                                                onClick={() => setResetTarget(null)}
                                            >
                                                Cancel
                                            </button>
                                        </form>
                                    ) : (
                                        <button
                                            type="button"
                                            className="reset-btn"
                                            onClick={() => startReset(username)}
                                        >
                                            Reset password
                                        </button>
                                    )}
                                </li>
                            ))}
                        </ul>

                        {resetError && <p className="error">{resetError}</p>}
                        {resetMessage && <p className="success">{resetMessage}</p>}
                    </section>
                )}
            </main>
        </div>
    );
}