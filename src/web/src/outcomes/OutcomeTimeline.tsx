import { useQueries } from "@tanstack/react-query";
import { useState } from "react";
import { listSessions, type Outcome, type Session } from "../api/work";
import { formatMoment } from "../ui/format";
import { ErrorNote, Status } from "../ui/parts";
import { refreshInterval, useWorkspace } from "../workspace";
import { useDescribe, useOutcomeLink } from "./useDescribe";

const hour = 3_600_000;
const longestWindow = 24 * hour;
const ticks = 6;

/** The period that a timeline shows, in milliseconds. It ends now. */
interface Period {
  start: number;
  end: number;
}

/** What ran, for every outcome that is open or ended less than a day ago. */
export function OutcomeTimeline({ outcomes }: { outcomes: Outcome[] }) {
  const [openedAt] = useState(() => Date.now());
  const recent = outcomes.filter(
    ({ mergedAt }) => !mergedAt || Date.parse(mergedAt) > openedAt - longestWindow,
  );
  const queries = useSessions(recent);
  // The last answer says until when the page knows what ran.
  const end = Math.max(0, ...queries.map(({ dataUpdatedAt }) => dataUpdatedAt));
  const error = queries.find((query) => query.error)?.error ?? null;

  return (
    <>
      <p className="soft" style={{ marginTop: 12 }}>
        What ran, up to a day back. No end dates, because they would be guesses.
      </p>
      <ErrorNote error={error} />
      {end > 0 && <Chart outcomes={recent} sessions={queries.map(({ data }) => data)} end={end} />}
    </>
  );
}

function useSessions(outcomes: Outcome[]) {
  const { organization } = useWorkspace();
  return useQueries({
    queries: outcomes.map((outcome) => ({
      // Asked once more when an outcome ends, and then no longer.
      queryKey: ["sessions", outcome.id, isOver(outcome)],
      queryFn: () => listSessions({ organizationId: organization.id, outcomeId: outcome.id }),
      refetchInterval: isOver(outcome) ? (false as const) : refreshInterval,
    })),
  });
}

interface ChartProps {
  outcomes: Outcome[];
  /** Those of each outcome, or undefined while they are not known. */
  sessions: (Session[] | undefined)[];
  end: number;
}

function Chart({ outcomes, sessions: known, end }: ChartProps) {
  const rows = outcomes.map((outcome, index) => ({
    outcome,
    sessions: (known[index] ?? []).filter((session) => endOf(session, end) > end - longestWindow),
  }));
  const starts = rows.flatMap(({ sessions }) => sessions.map(startOf));
  const period = { start: Math.max(Math.min(end - hour, ...starts), end - longestWindow), end };

  return (
    <div className="scroll">
      <div className="timeline">
        <Hours period={period} />
        {rows
          .filter(({ sessions, outcome }) => sessions.length > 0 || !isOver(outcome))
          .map(({ outcome, sessions }) => (
            <OutcomeRows key={outcome.id} outcome={outcome} sessions={sessions} period={period} />
          ))}
      </div>
    </div>
  );
}

const isOver = ({ state, mergedAt }: Outcome) => mergedAt !== null || state === "Rejected";
const startOf = ({ startedAt }: Session) => Date.parse(startedAt);
const endOf = ({ endedAt }: Session, now: number) => (endedAt ? Date.parse(endedAt) : now);

function Hours({ period: { start, end } }: { period: Period }) {
  return (
    <div className="timeline-row">
      <span />
      <div className="hours">
        {Array.from({ length: ticks }, (_, tick) => (
          <span
            key={tick}
            className="soft small"
            style={{ left: `${String((tick / ticks) * 100)}%` }}
          >
            {formatMoment(new Date(start + ((end - start) * tick) / ticks).toISOString())}
          </span>
        ))}
      </div>
    </div>
  );
}

function OutcomeRows(props: { outcome: Outcome; sessions: Session[]; period: Period }) {
  const { outcome, sessions, period } = props;
  const { describe } = useDescribe();
  const link = useOutcomeLink();
  const { tone, label } = describe(outcome);
  const planning = sessions.filter(({ taskId }) => taskId === null);

  return (
    <>
      <div className="timeline-row first">
        <a href={link(outcome)} className="clamp">
          {outcome.statement}
        </a>
        <Status tone={tone}>{label}</Status>
      </div>
      <Track title="Planning and handing over" sessions={planning} period={period} />
      {outcome.tasks.map(({ id, title }) => (
        <Track
          key={id}
          title={title}
          sessions={sessions.filter(({ taskId }) => taskId === id)}
          period={period}
        />
      ))}
    </>
  );
}

function Track(props: { title: string; sessions: Session[]; period: Period }) {
  return (
    <div className="timeline-row">
      <span className="soft clamp">{props.title}</span>
      <div className="track">
        {props.sessions.map((session) => (
          <Block key={session.id} session={session} period={props.period} />
        ))}
      </div>
    </div>
  );
}

const purposes: Record<Session["purpose"], string> = {
  Plan: "planned",
  Assign: "handed out work",
  Build: "built",
  Review: "reviewed",
  RaiseCap: "looked at the cap",
};
const looks: Record<Session["state"], string> = {
  Active: "running",
  Finished: "",
  Failed: "failed",
  Stopped: "failed",
};

function Block({ session, period }: { session: Session; period: Period }) {
  const { nameOf } = useDescribe();
  const share = (moment: number) =>
    (Math.max(moment - period.start, 0) / (period.end - period.start)) * 100;
  const left = share(startOf(session));
  const width = share(endOf(session, period.end)) - left;
  const until = session.endedAt ? formatMoment(session.endedAt) : "now";
  const label = `${nameOf(session.agentId)} ${purposes[session.purpose]}, ${formatMoment(session.startedAt)} to ${until}`;

  return (
    <span
      className={looks[session.state]}
      style={{ left: `${String(left)}%`, width: `${String(width)}%` }}
      role="img"
      aria-label={label}
      title={label}
    />
  );
}
