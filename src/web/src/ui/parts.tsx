import type { ReactNode } from "react";
import { Icon } from "./Icon";

export type Tone = "idle" | "running" | "good" | "you";

export function Status({ tone, children }: { tone: Tone; children: ReactNode }) {
  return <span className={`status ${tone}`}>{children}</span>;
}

export function BackLink({ to, children }: { to: string; children: ReactNode }) {
  return (
    <a className="back" href={to}>
      <Icon name="back" />
      {children}
    </a>
  );
}

/** Shows what went wrong, or nothing when nothing did. */
export function ErrorNote({ error }: { error: Error | null }) {
  return (
    error && (
      <p role="alert" className="error">
        {error.message}
      </p>
    )
  );
}

export function Tabs({
  tabs,
  current,
}: {
  tabs: [label: string, href: string][];
  current: string;
}) {
  return (
    <nav className="tabs">
      {tabs.map(([label, href]) => (
        <a key={href} href={href} aria-current={href === current ? "page" : undefined}>
          {label}
        </a>
      ))}
    </nav>
  );
}
