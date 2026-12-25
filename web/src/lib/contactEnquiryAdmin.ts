export type ContactEnquiryItem = {
  id: string;
  enquiryNumber: string;
  fullName: string;
  email: string;
  phoneNumber: string;
  businessName: string | null;
  enquiryType: string;
  status: string;
  emailNotificationStatus: string;
  emailSentAt: string | null;
  assignedAdminUserId: string | null;
  assignedAdminName: string | null;
  createdAt: string;
};

export type ContactEnquirySummary = { total: number; new: number; inProgress: number; resolved: number; closed: number };

export type ContactEnquiryList = { items: ContactEnquiryItem[]; page: number; pageSize: number; totalCount: number; summary: ContactEnquirySummary };

export type ContactEnquiryDetail = {
  enquiry: ContactEnquiryItem;
  message: string;
  resolvedAt: string | null;
  updatedAt: string;
  notes: { id: string; body: string; authorUserId: string; authorName: string; createdAt: string }[];
  deliveries: { id: string; recipient: string; templateKey: string; status: string; attemptCount: number; failureReason: string | null; queuedAt: string; sentAt: string | null }[];
};

export type ContactEnquiryAssignee = { userId: string; name: string; email: string };

export type ContactEnquiryFilters = { search: string; status: string; enquiryType: string; from: string; to: string; sort: "newest" | "oldest" };

export const emptyFilters: ContactEnquiryFilters = { search: "", status: "", enquiryType: "", from: "", to: "", sort: "newest" };

export function filterQuery(filters: ContactEnquiryFilters, page?: number, pageSize?: number) {
  const params = new URLSearchParams();
  if (filters.search.trim()) params.set("search", filters.search.trim());
  if (filters.status) params.set("status", filters.status);
  if (filters.enquiryType) params.set("enquiryType", filters.enquiryType);
  if (filters.from) params.set("from", filters.from);
  if (filters.to) params.set("to", filters.to);
  params.set("sort", filters.sort);
  if (page) params.set("page", String(page));
  if (pageSize) params.set("pageSize", String(pageSize));
  return params.toString();
}

export function notificationLabel(status: string) {
  return ({ Queued: "Queued", Sent: "Sent", Failed: "Failed", Disabled: "Notifications off", NotConfigured: "Not configured" } as Record<string, string>)[status] ?? status;
}

export function deliveryLabel(templateKey: string) {
  return ({ "Contact.Notification": "Team notification", "Contact.Acknowledgement": "Visitor acknowledgement" } as Record<string, string>)[templateKey] ?? templateKey;
}
