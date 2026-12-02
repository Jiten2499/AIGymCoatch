import { useEventListener } from 'expo';
import { useVideoPlayer, VideoView } from 'expo-video';
import { useCallback, useEffect, useId, useState } from 'react';
import { ActivityIndicator, Image, Pressable, StyleSheet, View } from 'react-native';
import { useIsFocused } from '@react-navigation/native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { getAuthBridge } from '../../../services/api/authBridge';
import { apiBaseUrl } from '../../../services/api/config';
import { imageDataUri } from '../../../services/api/image';
import type { ExerciseMediaSummary } from '../../fitness/types';

type ExerciseVideoPlayerProps = {
  media?: ExerciseMediaSummary | null;
  autoPlay?: boolean;
  loop?: boolean;
  muted?: boolean;
  compact?: boolean;
  height?: number;
};

const activeControllers = new Set<() => void>();

function toAbsoluteUrl(path: string | null | undefined): string | null {
  if (!path) {
    return null;
  }
  if (/^https?:\/\//i.test(path)) {
    return path;
  }
  return `${apiBaseUrl}${path.startsWith('/') ? path : `/${path}`}`;
}

export function ExerciseVideoPlayer({
  media,
  autoPlay = false,
  loop = true,
  muted = true,
  compact = false,
  height,
}: ExerciseVideoPlayerProps) {
  const theme = useTheme();
  const focused = useIsFocused();
  const instanceId = useId();
  const [started, setStarted] = useState(autoPlay);
  const [buffering, setBuffering] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [thumbUri, setThumbUri] = useState<string | null>(null);
  const streamUrl = toAbsoluteUrl(media?.streamUrl);
  const token = getAuthBridge().getAccessToken();
  const frameHeight = height ?? (compact ? 72 : 220);

  useEffect(() => {
    if (!media?.thumbnailUrl) {
      setThumbUri(null);
      return;
    }
    const controller = new AbortController();
    void imageDataUri(media.thumbnailUrl, controller.signal).then((uri) => {
      if (!controller.signal.aborted) {
        setThumbUri(uri);
      }
    });
    return () => controller.abort();
  }, [media?.thumbnailUrl]);

  const source =
    started && streamUrl && token
      ? {
          uri: streamUrl,
          headers: { Authorization: `Bearer ${token}` },
        }
      : null;

  const player = useVideoPlayer(source, (instance) => {
    instance.loop = loop;
    instance.muted = muted;
    instance.staysActiveInBackground = false;
  });

  useEffect(() => {
    player.loop = loop;
    player.muted = muted;
  }, [loop, muted, player]);

  useEffect(() => {
    if (!started || !source) {
      return;
    }

    const pauseSelf = () => {
      try {
        player.pause();
      } catch {
        /* ignore */
      }
    };

    for (const pause of [...activeControllers]) {
      pause();
    }
    activeControllers.clear();
    activeControllers.add(pauseSelf);

    try {
      player.play();
    } catch {
      setError('Unable to start playback.');
    }

    return () => {
      activeControllers.delete(pauseSelf);
      pauseSelf();
    };
  }, [player, source, started]);

  useEffect(() => {
    if (!focused) {
      try {
        player.pause();
      } catch {
        /* ignore */
      }
    }
  }, [focused, player]);

  useEventListener(player, 'statusChange', ({ status, error: playbackError }) => {
    setBuffering(status === 'loading');
    if (status === 'error') {
      setError(playbackError?.message ?? 'Playback failed.');
    }
  });

  const start = useCallback(() => {
    setError(null);
    setStarted(true);
  }, []);

  const retry = useCallback(() => {
    setError(null);
    setStarted(false);
    requestAnimationFrame(() => setStarted(true));
  }, []);

  if (!media?.videoAvailable || !media.streamUrl) {
    return null;
  }

  return (
    <View
      accessibilityLabel={`Exercise demonstration ${instanceId}`}
      style={{
        backgroundColor: theme.colors.surface,
        borderRadius: theme.radius.md,
        height: frameHeight,
        overflow: 'hidden',
        width: compact ? frameHeight : '100%',
      }}
    >
      {started && source ? (
        <VideoView player={player} style={StyleSheet.absoluteFill} contentFit="cover" nativeControls={!compact} />
      ) : (
        <Pressable accessibilityRole="button" onPress={start} style={StyleSheet.absoluteFill}>
          {thumbUri ? (
            <Image source={{ uri: thumbUri }} style={StyleSheet.absoluteFill} resizeMode="cover" />
          ) : (
            <View style={[StyleSheet.absoluteFill, { backgroundColor: theme.colors.surfaceMuted }]} />
          )}
          <View style={styles.playBadge}>
            <AppText tone="accent" variant="label">
              ▶
            </AppText>
          </View>
        </Pressable>
      )}

      {buffering ? (
        <View pointerEvents="none" style={styles.loading}>
          <ActivityIndicator color={theme.colors.accent} />
        </View>
      ) : null}

      {error ? (
        <Pressable onPress={retry} style={[StyleSheet.absoluteFill, styles.errorOverlay]}>
          <AppText tone="accent" variant="caption">
            Retry
          </AppText>
        </Pressable>
      ) : null}
    </View>
  );
}

const styles = StyleSheet.create({
  playBadge: {
    alignItems: 'center',
    bottom: 0,
    justifyContent: 'center',
    left: 0,
    position: 'absolute',
    right: 0,
    top: 0,
  },
  loading: {
    ...StyleSheet.absoluteFill,
    alignItems: 'center',
    justifyContent: 'center',
  },
  errorOverlay: {
    alignItems: 'center',
    backgroundColor: 'rgba(0,0,0,0.55)',
    justifyContent: 'center',
  },
});
