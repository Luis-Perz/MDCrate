/**
 * Groups notes into the sections shown in the note list:
 * "Today", "Yesterday", the month name for the current year
 * ("November"), or "Month Year" for older notes.
 */

export interface DateGroup<T> {
    label: string;
    items: T[];
}

function isSameDay(a: Date, b: Date): boolean {
    return a.getFullYear() === b.getFullYear()
        && a.getMonth() === b.getMonth()
        && a.getDate() === b.getDate();
}

const MONTHS = [
    "January", "February", "March", "April", "May", "June",
    "July", "August", "September", "October", "November", "December",
];

function groupLabel(date: Date, now: Date): string {
    if (isSameDay(date, now)) return "Today";

    const yesterday = new Date(now);
    yesterday.setDate(now.getDate() - 1);
    if (isSameDay(date, yesterday)) return "Yesterday";

    if (date.getFullYear() === now.getFullYear()) return MONTHS[date.getMonth()];

    return `${MONTHS[date.getMonth()]} ${date.getFullYear()}`;
}

/** Assumes `items` is already sorted newest-first (the API order). */
export function groupByDate<T>(items: T[], getDate: (item: T) => Date): DateGroup<T>[] {
    const now = new Date();
    const groups: DateGroup<T>[] = [];
    let current: DateGroup<T> | null = null;

    for (const item of items) {
        const label = groupLabel(getDate(item), now);
        if (!current || current.label !== label) {
            current = { label, items: [] };
            groups.push(current);
        }
        current.items.push(item);
    }

    return groups;
}

/** Compact list date: "9:31 PM" today, "Dec 22" within the year, "Dec 22, 2024" before. */
export function listDate(iso: string): string {
    const d = new Date(iso);
    const now = new Date();
    if (isSameDay(d, now)) {
        return d.toLocaleTimeString([], { hour: "numeric", minute: "2-digit" });
    }
    if (d.getFullYear() === now.getFullYear()) {
        return d.toLocaleDateString([], { month: "short", day: "numeric" });
    }
    return d.toLocaleDateString([], { month: "short", day: "numeric", year: "numeric" });
}