import LoginPage from "./pages/login";
import Home from './pages/home'
import NotePage from './pages/note'
import Settings from './pages/settings'
import {AuthCheck} from "./components/AuthCheck";
import {BrowserRouter, Routes, Route} from "react-router";

function App() {

  return (
    <>
        <BrowserRouter>
            <Routes>
                <Route path="/" element={<LoginPage />} />
                <Route path="/home" element={<AuthCheck><Home /></AuthCheck>} />
                <Route path="/notes/:id" element={<AuthCheck><NotePage /></AuthCheck>} />
                <Route path="/settings" element={<AuthCheck><Settings /></AuthCheck>} />
            </Routes>
        </BrowserRouter>
    </>
  )
}

export default App
