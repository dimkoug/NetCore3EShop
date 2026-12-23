// Dates and times are shown as the server wrote them, never moved to the time zone of the browser.
const longDate = new Intl.DateTimeFormat("en-IE", { dateStyle: "long", timeZone: "UTC" });

/** "2026-12-20", with or without a time behind it. */
export const day = (text: string) => longDate.format(new Date(text.slice(0, 10)));

/** "2026-12-20T18:00:00" as "20 December 2026, 18:00". */
export const moment = (text: string) => `${day(text)}, ${time(text)}`;

/** The day of the end only if it is another one. */
export const period = (start: string, end: string) =>
    `${moment(start)} to ${start.slice(0, 10) === end.slice(0, 10) ? time(end) : moment(end)}`;

const time = (text: string) => text.slice(11, 16);
