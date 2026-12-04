import { filterInbox, inboxFilterCounts } from './filterInbox';
import type { ChatInboxItem } from './types';

const rows: ChatInboxItem[] = [
  { conversationId: '1', otherUserId: 'a', displayName: 'Ada', role: 'Member', lastPreview: 'Hi', lastMessageAt: null, unreadCount: 2 },
  { conversationId: '2', otherUserId: 'b', displayName: 'Ben', role: 'Trainer', lastPreview: 'Ready', lastMessageAt: null, unreadCount: 0 },
  { conversationId: '3', otherUserId: 'c', displayName: 'Cam', role: 'Admin', lastPreview: 'Note', lastMessageAt: null, unreadCount: 1 },
];

describe('filterInbox', () => {
  it('counts and filters by unread trainers and members', () => {
    expect(inboxFilterCounts(rows)).toEqual({ all: 3, unread: 2, trainers: 1, members: 1 });
    expect(filterInbox(rows, 'unread').map((item) => item.conversationId)).toEqual(['1', '3']);
    expect(filterInbox(rows, 'trainers')).toHaveLength(1);
    expect(filterInbox(rows, 'members')).toHaveLength(1);
  });
});
