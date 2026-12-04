import type { ChatInboxFilter, ChatInboxItem } from './types';

export function filterInbox(items: ChatInboxItem[] | undefined, filter: ChatInboxFilter): ChatInboxItem[] {
  const rows = items ?? [];
  if (filter === 'unread') {
    return rows.filter((item) => item.unreadCount > 0);
  }
  if (filter === 'trainers') {
    return rows.filter((item) => item.role === 'Trainer');
  }
  if (filter === 'members') {
    return rows.filter((item) => item.role === 'Member');
  }
  return rows;
}

export function inboxFilterCounts(items: ChatInboxItem[] | undefined) {
  const rows = items ?? [];
  return {
    all: rows.length,
    unread: rows.filter((item) => item.unreadCount > 0).length,
    trainers: rows.filter((item) => item.role === 'Trainer').length,
    members: rows.filter((item) => item.role === 'Member').length,
  };
}
