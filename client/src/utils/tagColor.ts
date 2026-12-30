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

export function tagColor(name: string): string {
    const palette = [...PALETTE];
    const primary = palette[hashTag(name) % palette.length];

    // If this tag collides with one already used this session, walk the
    // palette until we find an unused color.
    if (!usedColors.has(primary)) {
        usedColors.add(primary);
        return primary;
    }

    for (let offset = 1; offset < palette.length; offset++) {
        const candidate = palette[(hashTag(name) + offset) % palette.length];
        if (!usedColors.has(candidate)) {
            usedColors.add(candidate);
            return candidate;
        }
    }

    // More distinct tags than colors: fall back to the hashed pick.
    return primary;
}

// Remembers which colors have been handed out so simultaneous tags differ.
const usedColors = new Set<string>();