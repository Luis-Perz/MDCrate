import {Navigate} from "react-router";
import {useEffect, useState} from "react";
import {authApi} from "../api/authApi.ts";

/**
 * Wraps a page that only the admin account may open.
 * - Not signed in -> redirect to the login page.
 * - Signed in as a non-admin -> redirect to /home with a note.
 */
export function AdminOnly({children}: {children: React.ReactNode}) {
    const [checking, setChecking] = useState(true);
    const [state, setState] = useState<"anon" | "admin" | "user">("anon");

    useEffect(() => {
        authApi.me()
            .then((user) => setState(user.isAdmin ? "admin" : "user"))
            .catch(() => setState("anon"))
            .finally(() => setChecking(false));
    }, []);

    if (checking) return <p>Loading ...</p>;
    if (state === "anon") return <Navigate to="/" replace />;
    if (state === "user") return <Navigate to="/home?reason=admin-only" replace />;

    return <>{children}</>;
}