import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { fireEvent } from '@testing-library/react-native';
import { renderWithProviders } from '../../../test/render';
import { ChatListScreen } from './ChatListScreen';

const mockDispatch = jest.fn();

const mockNavigate = jest.fn();

jest.mock('@react-navigation/native', () => {
  const actual = jest.requireActual<typeof import('@react-navigation/native')>('@react-navigation/native');
  return { ...actual, useNavigation: () => ({ dispatch: mockDispatch, navigate: mockNavigate }) };
});

jest.mock('../../licensing/api/featureQuery', () => ({
  useWorkspaceFeatures: () => ({ data: { GYM_CHAT: true }, isLoading: false, isError: false, refetch: jest.fn() }),
}));
jest.mock('../realtime', () => ({ useChatRealtime: () => undefined }));
jest.mock('../api/queries', () => ({
  useChatInbox: () => ({
    data: [{
      conversationId: 'c1',
      otherUserId: 'u1',
      displayName: 'Sam Kumar',
      role: 'Admin',
      lastPreview: 'Can we move the PT session?',
      lastMessageAt: '2026-12-03T10:00:00Z',
      unreadCount: 2,
      hasPhoto: false,
    }],
    isSuccess: true,
    isError: false,
    isLoading: false,
    error: null,
    refetch: jest.fn(),
  }),
}));

describe('ChatListScreen', () => {
  beforeEach(() => {
    mockDispatch.mockClear();
    mockNavigate.mockClear();
  });

  it('shows redesigned messages header, conversation rows, and compose action', async () => {
    const view = await renderWithProviders(<ChatListScreen />);
    expect(await view.findByText('Messages')).toBeTruthy();
    expect(view.getByText('Stay connected with your team.')).toBeTruthy();
    expect(view.getByText('Sam Kumar')).toBeTruthy();
    expect(view.getByText('Can we move the PT session?')).toBeTruthy();
    await fireEvent.press(view.getByLabelText('New chat'));
    expect(mockNavigate).toHaveBeenCalledWith('ChatNew');
  });

  it('filters to unread conversations', async () => {
    const view = await renderWithProviders(<ChatListScreen />);
    await fireEvent.press(view.getByLabelText('Unread 1'));
    expect(view.getByText('Sam Kumar')).toBeTruthy();
  });
});
