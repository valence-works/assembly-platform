import { useState } from "react";
import type { Outcome } from "../api/work";
import { Explain } from "./Explain";

/** Lets the founder stop an outcome at any moment. It asks first, because there is no way back. */
export function StopOutcome({ outcome }: { outcome: Outcome }) {
  const [isAsking, setIsAsking] = useState(false);

  return isAsking ? (
    <div className="calm stack">
      <Explain outcome={outcome} answer="reject" onBack={() => setIsAsking(false)} />
    </div>
  ) : (
    <div>
      <button className="button" onClick={() => setIsAsking(true)}>
        Stop this outcome
      </button>
    </div>
  );
}
