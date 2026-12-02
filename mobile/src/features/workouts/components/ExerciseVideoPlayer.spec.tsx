import { describe, expect, it, jest } from '@jest/globals';
import { render } from '@testing-library/react-native';
import type { ExerciseMediaSummary } from '../../fitness/types';

jest.mock('expo-video', () => ({
  useVideoPlayer: () => ({
    loop: true,
    muted: true,
    play: jest.fn(),
    pause: jest.fn(),
    addListener: jest.fn(),
  }),
  VideoView: 'VideoView',
}));

jest.mock('expo', () => ({
  useEventListener: jest.fn(),
}));

jest.mock('@react-navigation/native', () => ({
  useIsFocused: () => true,
}));

jest.mock('../../../app/providers/ThemeProvider', () => ({
  useTheme: () => ({
    colors: { surface: '#123', surfaceMuted: '#234', accent: '#C7FF4A', text: '#fff', muted: '#999', danger: '#f00' },
    radius: { md: 12 },
    typography: {
      label: { fontSize: 14, lineHeight: 18, fontWeight: '600' },
      caption: { fontSize: 12, lineHeight: 16, fontWeight: '400' },
    },
  }),
}));

jest.mock('../../../services/api/authBridge', () => ({
  getAuthBridge: () => ({ getAccessToken: () => 'token-123' }),
}));

jest.mock('../../../services/api/config', () => ({
  apiBaseUrl: 'http://localhost:8080',
}));

jest.mock('../../../services/api/image', () => ({
  imageDataUri: jest.fn(async () => null),
}));

import { ExerciseVideoPlayer } from './ExerciseVideoPlayer';

const media: ExerciseMediaSummary = {
  id: 'media-1',
  videoAvailable: true,
  streamUrl: '/api/v1/exercise-media/media-1/stream',
  thumbnailUrl: '/api/v1/exercise-media/thumb-1/content',
  durationSeconds: 5,
  contentType: 'video/mp4',
};

describe('ExerciseVideoPlayer', () => {
  it('renders a playable thumbnail shell when media is available', async () => {
    const screen = await render(<ExerciseVideoPlayer media={media} />);
    expect(screen.getByText('▶')).toBeTruthy();
  });

  it('renders nothing when media is missing', async () => {
    const screen = await render(<ExerciseVideoPlayer media={null} />);
    expect(screen.toJSON()).toBeNull();
  });
});
