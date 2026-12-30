import LoginPage from "./pages/login";
import Home from "./pages/home";
import NotePage from "./pages/note";
import Settings from "./pages/settings";
import { AuthCheck } from "./components/AuthCheck";
import { createBrowserRouter, Navigate, RouterProvider } from "react-router";

// A data router, because the unsaved-changes warning (useBlocker) needs one.
const router = createBrowserRouter([
    { path: "/", element: <LoginPage /> },
    { path: "/home", element: <AuthCheck><Home /></AuthCheck> },
    { path: "/notes/:id", element: <AuthCheck><NotePage /></AuthCheck> },
    { path: "/settings", element: <AuthCheck><Settings /></AuthCheck> },
    { path: "*", element: <Navigate to="/home" replace /> },
]);

export default function App() {
    return <RouterProvider router={router} />;
}
