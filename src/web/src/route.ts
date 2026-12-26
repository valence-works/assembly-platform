import { useSyncExternalStore } from "react";

function subscribe(onChange: () => void) {
  window.addEventListener("hashchange", onChange);
  return () => window.removeEventListener("hashchange", onChange);
}

/** The parts of the address after the #, such as ["harbor", "outcomes"]. It changes when a link is followed. */
export function useRoute(): string[] {
  const hash = useSyncExternalStore(subscribe, () => window.location.hash);
  return hash.replace(/^#\//, "").split("/").filter(Boolean);
}

/** The address of a page. */
export const linkTo = (...parts: string[]) => `#/${parts.join("/")}`;

export function goTo(link: string) {
  window.location.hash = link;
}
