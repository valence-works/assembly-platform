import { useState } from "react";
import { useRequest } from "../api/useRequest";
import { type Rules, setRules } from "../api/work";
import { onSubmit, SaveRow, Setting } from "../ui/forms";
import { useWorkspace } from "../workspace";
import { type Choice, choices } from "./choices";

export function RulesTab() {
  const workspace = useWorkspace();
  const [rules, setChanged] = useState(workspace.rules);
  const save = useRequest((_, changed: Rules) => setRules(workspace.organization.id, changed));
  const change = (part: Partial<Rules>) => setChanged({ ...rules, ...part });

  return (
    <form onSubmit={onSubmit(() => save.mutate(rules))}>
      <Setting
        title="Cap per task"
        help="In dollars, for everybody who works on the task together. Planning has the same cap."
      >
        <Amount
          value={rules.spendingCap ?? 0}
          onChange={(spendingCap) => change({ spendingCap })}
        />
      </Setting>
      <RaisingField rules={rules} onChange={change} />
      {choices.map((choice) => (
        <ChoiceField key={choice.name} choice={choice} rules={rules} onChange={change} />
      ))}
      <AlwaysTrue />
      <SaveRow
        isReady
        request={save}
        note="For every project. Outcomes that already run keep the rules they started with."
      />
    </form>
  );
}

interface FieldProps {
  rules: Rules;
  onChange: (part: Partial<Rules>) => void;
}

/** Who may raise the cap of a task that needs more. */
function RaisingField({ rules, onChange }: FieldProps) {
  const limit = rules.leadMayRaiseCapTo ?? null;

  return (
    <fieldset className="setting">
      <div>
        <h2>Raising a cap</h2>
        <p className="soft">What happens when a task needs more money.</p>
      </div>
      <div>
        <Option
          question="cap"
          label="Only I can raise it"
          note="The task pauses until you answer."
          isPicked={limit === null}
          onPick={() => onChange({ leadMayRaiseCapTo: null })}
        />
        <Option
          question="cap"
          label="The coordinator may raise it, up to a limit"
          note="You are asked only above that."
          isPicked={limit !== null}
          onPick={() => onChange({ leadMayRaiseCapTo: (rules.spendingCap ?? 0) * 2 })}
        />
        {limit !== null && (
          <label className="row option">
            At most, in dollars per task
            <Amount
              value={limit}
              onChange={(leadMayRaiseCapTo) => onChange({ leadMayRaiseCapTo })}
            />
          </label>
        )}
      </div>
    </fieldset>
  );
}

function Amount({ value, onChange }: { value: number; onChange: (value: number) => void }) {
  return (
    <input
      className="field amount"
      type="number"
      step="0.01"
      required
      defaultValue={value}
      onChange={(event) => onChange(event.target.valueAsNumber)}
    />
  );
}

function ChoiceField({ choice, rules, onChange }: FieldProps & { choice: Choice }) {
  return (
    <fieldset className="setting">
      <div>
        <h2>{choice.title}</h2>
        <p className="soft">{choice.help}</p>
      </div>
      <div>
        {choice.options.map(({ rule, label, note }) => (
          <Option
            key={label}
            question={choice.name}
            label={label}
            note={note}
            isPicked={rules[choice.name] === rule[choice.name]}
            onPick={() => onChange(rule)}
          />
        ))}
      </div>
    </fieldset>
  );
}

interface OptionProps {
  /** The question it answers, so that the arrow keys move between its answers. */
  question: string;
  label: string;
  note: string;
  isPicked: boolean;
  onPick: () => void;
}

function Option(props: OptionProps) {
  return (
    <label className="option">
      <input type="radio" name={props.question} checked={props.isPicked} onChange={props.onPick} />
      <span>
        <b>{props.label}</b>
        <br />
        <span className="soft">{props.note}</span>
      </span>
    </label>
  );
}

function AlwaysTrue() {
  return (
    <section className="setting">
      <div>
        <h2>Always true</h2>
        <p className="soft">No rule or role can change these.</p>
      </div>
      <div className="stack">
        <p>Nobody reviews a version they built.</p>
        <p>Assembly only merges what was reviewed. A commit that comes later stops the merge.</p>
        <p>Agents never push to GitHub or merge. Assembly does, following your rules.</p>
      </div>
    </section>
  );
}
