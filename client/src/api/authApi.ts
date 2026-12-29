import {request, type User} from './clientNotesApi'

export const authApi = {
    login: (username: string, password: string) =>
        request<{message: string}>("/api/auth/login", {
            method: "POST",
            body: JSON.stringify({username, password}),
        }),
    logout: () =>
        request<void>("/api/auth/logout", {method: "POST"}),
    me: () => request<User>("/api/auth/me"),
};