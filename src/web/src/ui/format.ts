const money = new Intl.NumberFormat("en", { style: "currency", currency: "USD" });
const time = new Intl.DateTimeFormat(undefined, { hour: "2-digit", minute: "2-digit" });
const day = new Intl.DateTimeFormat(undefined, { day: "numeric", month: "short" });

export const formatMoney = (amount: number) => money.format(amount);

/** The time, with the day in front of it when that is not today. */
export function formatMoment(moment: string): string {
  const date = new Date(moment);
  const isToday = date.toDateString() === new Date().toDateString();
  return isToday ? time.format(date) : `${day.format(date)}, ${time.format(date)}`;
}

/** What people recognize a repository by: "acme/invoicing" for "https://github.com/acme/invoicing.git". */
export const formatRepository = (url: string) =>
  new URL(url).pathname
    .replace(/^\/|\/$|\.git$/g, "")
    .split("/")
    .slice(-2)
    .join("/");

/** Joins names the way one says them: "Ada, Bo and Cy". */
export const formatList = (names: string[]) =>
  new Intl.ListFormat("en", { type: "conjunction", style: "long" }).format(names);
