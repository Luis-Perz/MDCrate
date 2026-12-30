import {request, type User} from './clientNotesApi'

export const authApi = {
    login: (username: string, password: string) =>
        request<{message: string; isAdmin: boolean}>("/api/auth/login", {
            method: "POST",
            body: JSON.stringify({username, password}),
        }),
    register: (username: string, password: string) =>
        request<{message: string; isAdmin: boolean}>("/api/auth/register", {
            method: "POST",
            body: JSON.stringify({username, password}),
        }),
    // 4.2: whether new sign-ups are enabled on the server.
    registrationStatus: () =>
        request<{allowed: boolean}>("/api/auth/registration-status"),
    logout: () =>
        request<void>("/api/auth/logout", {method: "POST"}),
    me: () => request<User & {isAdmin: boolean}>("/api/auth/me"),

    // --- Password / account management ---

    // Signed-in user changes their own password.
    changePassword: (currentPassword: string, newPassword: string) =>
        request<{message: string}>("/api/auth/change-password", {
            method: "POST",
            body: JSON.stringify({currentPassword, newPassword}),
        }),

    // Admin only: list non-admin accounts.
    users: () =>
        request<{username: string}[]>("/api/auth/users"),

    // Admin only: set a new password for another account.
    resetPassword: (username: string, newPassword: string) =>
        request<{message: string}>("/api/auth/users/reset-password", {
            method: "POST",
            body: JSON.stringify({username, newPassword}),
        }),
};