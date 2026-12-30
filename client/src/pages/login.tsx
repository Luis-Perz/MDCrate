import {useEffect, useState, type SubmitEvent} from "react";
import { useNavigate } from "react-router";
import {authApi} from "../api/authApi";
import {ApiError} from "../api/clientNotesApi";
import {usePageTitle} from "../usePageTitle";
import "../css/login.css"

export default function LoginPage() {
    const [mode, setMode] = useState<"login" | "signup">("login");
    const [username, setUsername] = useState("");
    const [password, setPassword] = useState("");
    const [confirmPassword, setConfirmPassword] = useState("");
    const [error, setError] = useState<string |null>(null);
    // 4.2: null = still loading, or the server couldn't be reached; in both
    // cases we show the button and let the server reject the attempt.
    const [registrationAllowed, setRegistrationAllowed] = useState<boolean | null>(null);
    const navigate = useNavigate();

    usePageTitle(mode === "login" ? "Log in" : "Sign up");

    useEffect(() => {
        let cancelled = false;
        authApi.registrationStatus()
            .then((res) => { if (!cancelled) setRegistrationAllowed(res.allowed); })
            .catch((err) => console.error("Could not check registration status:", err));
        return () => { cancelled = true; };
    }, []);

    const switchMode = () => {
        setMode(mode === "login" ? "signup" : "login");
        setError(null);
        setPassword("");
        setConfirmPassword("");
    };

    const submit = async (e: SubmitEvent) =>{
        e.preventDefault();
        setError(null);
        // Trim leading/trailing whitespace so "admin" and "admin " are the same login.
        const trimmedUsername = username.trim();
        if (trimmedUsername.length === 0) {
            setError("Enter a username.");
            return;
        }
        try{
            if (mode === "login") {
                await authApi.login(trimmedUsername, password);
            } else {
                if (password !== confirmPassword) {
                    setError("Passwords do not match.");
                    return;
                }
                try {
                    await authApi.register(trimmedUsername, password);
                } catch (err) {
                    setError(err instanceof ApiError && err.messages.length > 0
                        ? err.messages.join(" ")
                        : "Could not create the account. Try again.");
                    return;
                }
            }
            navigate("/home");
        }catch(err){
            console.error("Login failed:", err);
            const status = err instanceof ApiError ? err.status : 0;
            // 7.1: surface the server's own message when it has one (e.g. the
            // lockout notice) instead of a generic string, but never stringify
            // the whole error object — that's what used to show up as garbage
            // on the page.
            const serverMessage = err instanceof ApiError && err.messages.length > 0
                ? err.messages.join(" ")
                : null;
            setError(
                serverMessage
                ?? (status === 401 ? "Wrong username or password."
                : status === 429 ? "Too many attempts. Wait a few minutes and try again."
                : "Couldn't reach the server. Try again."));
        }
    };

    const isSignup = mode === "signup";

    return (
        <section className="login-page">
            <form className="login-form" onSubmit={submit}>
                <img src="/MD.png" alt="MD crate logo"/>
                <div className="login-inputs">
                    <input type="text" value={username}
                           onChange={(e) => setUsername(e.target.value)}
                           placeholder="Enter username" required />
                    <input type="password" value={password}
                           onChange={(e) => setPassword(e.target.value)}
                           placeholder="Enter password" required />
                    {isSignup && (
                        <input type="password" value={confirmPassword}
                               onChange={(e) => setConfirmPassword(e.target.value)}
                               placeholder="Confirm password" required />
                    )}
                    {error && <p className="error">{error}</p>}
                    <button className="login-btn" type="submit">
                        {isSignup ? "Create account" : "Log In"}
                    </button>
                    {(registrationAllowed !== false) && (
                        <button className="login-switch" type="button" onClick={switchMode}>
                            {isSignup ? "Already have an account? Log in" : "Create an account"}
                        </button>
                    )}
                </div>
            </form>
        </section>
    );
}