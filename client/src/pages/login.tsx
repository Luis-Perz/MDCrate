import {useState, type SubmitEvent} from "react";
import { useNavigate } from "react-router";
import {authApi} from "../api/authApi";
import {usePageTitle} from "../usePageTitle";
import "../css/login.css"

export default function LoginPage() {
    const [mode, setMode] = useState<"login" | "signup">("login");
    const [username, setUsername] = useState("");
    const [password, setPassword] = useState("");
    const [confirmPassword, setConfirmPassword] = useState("");
    const [error, setError] = useState<string |null>(null);
    const navigate = useNavigate();

    usePageTitle(mode === "login" ? "Log in" : "Sign up");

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
                } catch {
                    setError("Could not create the account. Check the username and password rules.");
                    return;
                }
            }
            navigate("/home");
        }catch(err){
            console.error("Login failed:", err);
            setError("Login failed. Check your username and password.");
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
                    <button className="login-switch" type="button" onClick={switchMode}>
                        {isSignup ? "Already have an account? Log in" : "Create an account"}
                    </button>
                </div>
            </form>
        </section>
    );
}