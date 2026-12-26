import type { ReactNode } from "react";
import { Icon } from "../ui/Icon";

/** One line of a list that opens a page. */
export function Row(props: { href: string; title: string; note: string; children: ReactNode }) {
  return (
    <a href={props.href}>
      <span>
        <h3>{props.title}</h3>
        <span className="soft">{props.note}</span>
      </span>
      <span>{props.children}</span>
      <Icon name="open" />
    </a>
  );
}
