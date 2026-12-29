import {useState, type SubmitEvent} from "react";
import { useNavigate } from "react-router";
import {authApi} from "../api/authApi";
import "../css/login.css"

export default function LoginPage() {
    const [username, setUsername] = useState("");
    const [password, setPassword] = useState("");
    const [error, setError] = useState<string |null>(null);
    const navigate = useNavigate();

    const loginUser = async (e: SubmitEvent) =>{
        e.preventDefault();
        setError(null);
        try{
            await authApi.login(username, password);
            navigate("/home");
        }catch(err){
            console.error("Login failed:", err);
            setError("Login failed. Check your username and password.");
        }
    };

    return (
        <section className="login-page">
            <form className="login-form" onSubmit={loginUser}>
                <img src="/MD.png" alt="MD crate logo"/>
                <div className="login-inputs">
                    <input type="text" value={username}
                           onChange={(e) => setUsername(e.target.value)}
                           placeholder="Enter username" required />
                    <input type="password" value={password}
                           onChange={(e) => setPassword(e.target.value)}
                           placeholder="Enter password" required />
                    {error && <p className="error">{error}</p>}
                    <button className="login-btn" type="submit">Log In</button>
                </div>
            </form>
        </section>
    );
}