/**
 * Double-submit cookie CSRF helper.
 *
 * The backend (Program.cs) issues an "XSRF-TOKEN" cookie that JS can read
 * (HttpOnly = false). Every mutating request echoes that value back in the
 * "X-XSRF-TOKEN" header, which ASP.NET Core's antiforgery middleware then
 * validates. A foreign site can cause the cookie to be sent, but it can't
 * read it or set the header, so forged requests are rejected.
 */

const TOKEN_COOKIE = "XSRF-TOKEN";
const TOKEN_HEADER = "X-XSRF-TOKEN";

function readCookie(name: string): string | null {
    const match = document.cookie
        .split("; ")
        .find((row) => row.startsWith(`${name}=`));
    return match ? decodeURIComponent(match.slice(name.length + 1)) : null;
}

/**
 * Build the headers for a fetch call: Content-Type plus the CSRF token when
 * one is available. Mutating requests without a token will fail server-side,
 * which is the point — the token only exists for same-origin pages.
 */
export function withCsrfHeaders(extra?: HeadersInit): Headers {
    const headers = new Headers({
        "Content-Type": "application/json",
        ...(extra as Record<string, string> | undefined),
    });
    const token = readCookie(TOKEN_COOKIE);
    if (token) headers.set(TOKEN_HEADER, token);
    return headers;
}