import { addAgent, addRole, type Permission, pickLead, setPermissions } from "../api/organization";

interface StarterRole {
  name: string;
  instructions: string;
  permissions: Permission[];
  agents: string[];
}

const starterRoles: StarterRole[] = [
  {
    name: "Lead",
    instructions:
      "Turn each outcome into the fewest tasks that prove it. Give every task a check that can fail. Run outcomes side by side, unless they change the same code.",
    permissions: ["Plan", "Assign", "AskFounder"],
    agents: ["Mara"],
  },
  {
    name: "Builder",
    instructions:
      "Make the smallest change that passes the check. Write the failing test first. Save your work as you go.",
    permissions: ["Submit", "AskFounder"],
    agents: ["Theo", "Noor"],
  },
  {
    name: "Reviewer",
    instructions:
      "Try to break the change. Run the tests yourself. Report what a customer would notice first. If you find nothing, say what you tried.",
    permissions: ["ReportFinding", "ApproveReview"],
    agents: ["Ines", "Sam"],
  },
];

/** Everything needs an id, and trying again needs the same ones, so they are made before the first try. */
export const makeStarterIds = () =>
  starterRoles.map(({ agents }) => ({
    role: crypto.randomUUID(),
    agents: agents.map(() => crypto.randomUUID()),
  }));

/** Gives a team a lead, two builders and two reviewers. Does nothing twice when called again. */
export async function addStarterTeam(
  organizationId: string,
  teamId: string,
  ids: ReturnType<typeof makeStarterIds>,
) {
  for (const [index, { agents, permissions, name, instructions }] of starterRoles.entries()) {
    const own = ids[index];
    if (!own) {
      throw new Error("Each starter role needs its own ids.");
    }

    await addRole({ organizationId, id: own.role }, { name, instructions, teamId });
    await setPermissions(organizationId, own.role, permissions);
    for (const [position, id] of own.agents.entries()) {
      await addAgent({ organizationId, id }, { name: agents[position] ?? "", roleId: own.role });
    }
  }

  // The lead comes first, because the others follow its plan.
  await pickLead({ organizationId, id: teamId }, ids[0]?.agents[0] ?? "");
}
