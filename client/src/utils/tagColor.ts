const PALETTE: string[] = [
    "#f7768e", // red
    "#ff9e64", // orange
    "#e0af68", // amber
    "#9ece6a", // green
    "#73daca", // teal
    "#7dcfff", // sky
    "#7aa2f7", // blue
    "#9d7cd8", // violet
    "#bb9af7", // purple
    "#f6c384", // sand
    "#b4f9f8", // pale cyan
    "#c3e88d", // lime
];

// Stable 32-bit hash of the tag name (FNV-1a style), so colors never shuffle.
function hashTag(name: string): number {
    let hash = 2166136261;
    for (let i = 0; i < name.length; i++) {
        hash ^= name.charCodeAt(i);
        hash = Math.imul(hash, 16777619);
    }
    return hash >>> 0;
}

// Remembers each tag's color, so a tag looks the same everywhere it appears.
const assigned = new Map<string, string>();

export function tagColor(name: string): string {
    const existing = assigned.get(name);
    if (existing) return existing;

    // Start at the hashed color and take the first one no other tag is using.
    const used = new Set(assigned.values());
    const start = hashTag(name) % PALETTE.length;
    let color = PALETTE[start];
    for (let offset = 0; offset < PALETTE.length; offset++) {
        const candidate = PALETTE[(start + offset) % PALETTE.length];
        if (!used.has(candidate)) {
            color = candidate;
            break;
        }
    }

    assigned.set(name, color);
    return color;
}
