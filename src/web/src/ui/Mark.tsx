const shapes = [
  "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20Zm0 6a4 4 0 1 1 0 8 4 4 0 0 1 0-8Z",
  "M4 4h7v7H4zM13 13h7v7h-7zM13 4h7v7h-7z",
  "M12 2l10 10-10 10L2 12z",
  "M12 3l10 18H2z",
  "M2 12a10 10 0 0 1 20 0zM7 14h10a5 5 0 0 1-10 0z",
  "M3 3h8a10 10 0 0 1 10 10v8h-8A10 10 0 0 1 3 11z",
  "M12 2l3 7 7 3-7 3-3 7-3-7-7-3 7-3z",
  "M3 5h18v5H3zM3 14h11v5H3z",
  "M3 6h18L12 21z",
  "M9 3h6v6h6v6h-6v6H9v-6H3V9h6z",
  "M3 21V3a18 18 0 0 1 18 18z",
];
const colours = [
  ["#10131a", "#ffffff"],
  ["#cfdcff", "#2146c7"],
  ["#ddd3fb", "#5a35b8"],
  ["#c4ede1", "#0b6650"],
  ["#ffd5df", "#a8234c"],
  ["#ffe3ad", "#80500a"],
  ["#0b4f4a", "#ffffff"],
  ["#d9e8b8", "#46600d"],
  ["#c9e6fb", "#0d5686"],
  ["#f6d3f1", "#8a2a7e"],
  ["#ffd9c7", "#98400f"],
] as const;

/** The two last parts of an id are random, so one picks the shape and the other the colour. */
function pick(id: string) {
  const shape = parseInt(id.slice(-6), 16) % shapes.length;
  const colour = parseInt(id.slice(-12, -6), 16) % colours.length;
  return { shape: shapes[shape], colour: colours[colour] ?? colours[0] };
}

interface Props {
  agent: { id: string; name: string };
  size?: "tiny" | "big";
}

/** The picture of an agent, which follows from its id and so never changes. */
export function Mark({ agent, size }: Props) {
  const { shape, colour } = pick(agent.id);
  const [background, color] = colour;

  return (
    <span className={`mark ${size ?? ""}`} style={{ background, color }} title={agent.name}>
      <svg viewBox="0 0 24 24" fill="currentColor" role="img" aria-label={agent.name}>
        <path d={shape} />
      </svg>
    </span>
  );
}
