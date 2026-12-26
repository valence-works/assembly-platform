import type { Permission } from "../api/organization";

export const permissionLabels: Record<Permission, string> = {
  Plan: "Make the plan",
  Assign: "Hand out work and order outcomes",
  Submit: "Submit a version",
  ReportFinding: "Report a finding",
  ApproveReview: "Approve a review",
  AskFounder: "Ask you a question",
};

export const allPermissions = Object.keys(permissionLabels) as Permission[];
