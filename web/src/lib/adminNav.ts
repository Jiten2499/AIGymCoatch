export type AdminLink = readonly [string, string];

export type AdminGroup = { title: string; links: readonly AdminLink[] };

const baseGroups: AdminGroup[] = [
  { title: "Overview", links: [["Overview", "/admin"]] },
  { title: "AI", links: [["Connections", "/admin/llm"], ["Models", "/admin/models"]] },
  { title: "Exercise Library", links: [["Exercise Media", "/admin/exercises/media"]] },
  { title: "Directory", links: [["Tenants", "/admin/tenants"], ["Registrations", "/admin/registrations"], ["Users", "/admin/users"]] },
  { title: "Enquiries", links: [["Contact Enquiries", "/admin/contact-enquiries"]] },
  { title: "Licensing", links: [["Plans", "/admin/plans"], ["Features", "/admin/features"], ["Subscriptions", "/admin/licenses"], ["Seats", "/admin/assignments"], ["Expiring", "/admin/expiring"]] },
  { title: "System Settings", links: [["Email & Delivery", "/admin/email"], ["Google Drive", "/admin/integrations"], ["Razorpay", "/admin/integrations/razorpay"], ["Logging", "/admin/logging"], ["GrowFit builds", "/admin/growfit"], ["Contact & Enquiries", "/admin/settings/contact"]] },
  { title: "SaaS billing", links: [["Subscriptions", "/admin/billing"]] },
  { title: "Audit", links: [["Activity", "/admin/audit"]] },
];

export function adminGroups(canMonitorJobs: boolean): AdminGroup[] {
  if (!canMonitorJobs) {
    return baseGroups;
  }
  return [...baseGroups, { title: "System", links: [["Background Jobs", "/admin/jobs"]] }];
}
