import { useCallback, useEffect, useState } from 'react';
import { AppState, type AppStateStatus } from 'react-native';

export function useRestTimer() {
  const [endsAt, setEndsAt] = useState<number | null>(null);
  const [pausedRemaining, setPausedRemaining] = useState<number | null>(null);
  const [now, setNow] = useState(() => Date.now());

  const remaining = pausedRemaining != null
    ? pausedRemaining
    : endsAt != null
      ? Math.max(0, Math.ceil((endsAt - now) / 1000))
      : 0;
  const active = remaining > 0;
  const paused = pausedRemaining != null;

  useEffect(() => {
    if (!endsAt || pausedRemaining != null) {
      return;
    }
    const id = setInterval(() => setNow(Date.now()), 250);
    return () => clearInterval(id);
  }, [endsAt, pausedRemaining]);

  useEffect(() => {
    const onChange = (state: AppStateStatus) => {
      if (state === 'active') {
        setNow(Date.now());
      }
    };
    const sub = AppState.addEventListener('change', onChange);
    return () => sub.remove();
  }, []);

  const start = useCallback((seconds: number) => {
    const safe = Math.max(0, Math.round(seconds));
    if (safe <= 0) {
      setEndsAt(null);
      setPausedRemaining(null);
      return;
    }
    setPausedRemaining(null);
    setEndsAt(Date.now() + safe * 1000);
    setNow(Date.now());
  }, []);

  const addSeconds = useCallback((seconds: number) => {
    if (pausedRemaining != null) {
      setPausedRemaining(pausedRemaining + seconds);
      return;
    }
    if (endsAt == null) {
      start(seconds);
      return;
    }
    setEndsAt(endsAt + seconds * 1000);
  }, [endsAt, pausedRemaining, start]);

  const skip = useCallback(() => {
    setEndsAt(null);
    setPausedRemaining(null);
  }, []);

  const togglePause = useCallback(() => {
    if (pausedRemaining != null) {
      setEndsAt(Date.now() + pausedRemaining * 1000);
      setPausedRemaining(null);
      setNow(Date.now());
      return;
    }
    if (endsAt == null) {
      return;
    }
    setPausedRemaining(Math.max(0, Math.ceil((endsAt - Date.now()) / 1000)));
    setEndsAt(null);
  }, [endsAt, pausedRemaining]);

  return { remaining, active, paused, start, addSeconds, skip, togglePause };
}

export function formatClock(seconds: number): string {
  const minutes = Math.floor(seconds / 60);
  const remain = seconds % 60;
  return `${String(minutes).padStart(2, '0')}:${String(remain).padStart(2, '0')}`;
}
