import {Navigate} from "react-router";
import {useEffect, useState} from "react";
import {authApi} from "../api/authApi.ts";

export function AuthCheck({children}: {children: React.ReactNode}) {
    const [checking, setChecking] = useState(true);
    const [loggedIn, setLoggedIn] = useState(false);

    useEffect(() => {
        authApi.me()
        .then (() => setLoggedIn(true))
        .catch(() => setLoggedIn(false))
        .finally(() => setChecking(false));
    }, []);
    if (checking) return <p>Loading ...</p>;
    return loggedIn ? <>{children}</> : <Navigate to="/" replace />
}