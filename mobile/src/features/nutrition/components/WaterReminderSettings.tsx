import DateTimePicker, { type DateTimePickerEvent } from '@react-native-community/datetimepicker';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Platform, Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { formatMinutesOfDay } from '../waterReminders/waterReminderSchedule';
import { scheduleSnooze, scheduleTestReminder } from '../waterReminders/waterReminderService';
import {
  waterReminderIntervals,
  waterReminderSnoozeOptions,
  waterReminderWeekdays,
  type WaterReminderPrefs,
  type WaterReminderWeekday,
} from '../waterReminders/waterReminderTypes';

const dayLabels: Record<WaterReminderWeekday, string> = {
  1: 'Sun',
  2: 'Mon',
  3: 'Tue',
  4: 'Wed',
  5: 'Thu',
  6: 'Fri',
  7: 'Sat',
};

function minutesToDate(minutes: number): Date {
  const date = new Date();
  date.setHours(Math.floor(minutes / 60), minutes % 60, 0, 0);
  return date;
}

function dateToMinutes(date: Date): number {
  return date.getHours() * 60 + date.getMinutes();
}

type Props = {
  busy: boolean;
  nextLabel: string | null;
  onError: (message: string) => void;
  onMessage: (message: string) => void;
  onPersist: (next: WaterReminderPrefs) => void;
  prefs: WaterReminderPrefs;
};

export function WaterReminderSettings({ busy, nextLabel, onError, onMessage, onPersist, prefs }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const [picking, setPicking] = useState<'start' | 'end' | null>(null);

  const onTimePicked = (which: 'start' | 'end', event: DateTimePickerEvent, date?: Date) => {
    if (Platform.OS === 'android') {
      setPicking(null);
    }
    if (event.type === 'dismissed' || !date) {
      return;
    }
    const minutes = dateToMinutes(date);
    const next = {
      ...prefs,
      startMinutes: which === 'start' ? minutes : prefs.startMinutes,
      endMinutes: which === 'end' ? minutes : prefs.endMinutes,
    };
    if (next.endMinutes <= next.startMinutes) {
      onError(t('nutrition.waterReminderInvalidHours'));
      return;
    }
    onPersist(next);
  };

  const toggleDay = (day: WaterReminderWeekday) => {
    const selected = prefs.days.includes(day);
    const days = selected ? prefs.days.filter((item) => item !== day) : [...prefs.days, day];
    if (days.length === 0) {
      onError(t('nutrition.waterReminderNeedDay'));
      return;
    }
    onPersist({ ...prefs, days });
  };

  return (
    <>
      <AppText tone="accent" variant="caption">{t('nutrition.waterReminderStatusActive')}</AppText>
      {nextLabel ? <AppText tone="muted" variant="caption">{t('nutrition.waterReminderNext', { time: nextLabel })}</AppText> : null}

      <AppText variant="caption">{t('nutrition.waterReminderFrequency')}</AppText>
      <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
        {waterReminderIntervals.map((interval) => {
          const selected = prefs.intervalMinutes === interval;
          return (
            <Pressable
              key={interval}
              onPress={() => onPersist({ ...prefs, intervalMinutes: interval })}
              style={{
                backgroundColor: selected ? theme.colors.accent : theme.colors.surfaceMuted,
                borderRadius: theme.radius.pill,
                paddingHorizontal: theme.spacing.md,
                paddingVertical: theme.spacing.sm,
              }}
            >
              <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text, fontWeight: '600' }}>
                {t('nutrition.waterReminderEveryMinutes', { count: interval })}
              </AppText>
            </Pressable>
          );
        })}
      </View>

      <AppText variant="caption">{t('nutrition.waterReminderActiveHours')}</AppText>
      <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
        <Pressable
          onPress={() => setPicking('start')}
          style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.md, flex: 1, padding: theme.spacing.md }}
        >
          <AppText tone="muted" variant="caption">{t('nutrition.waterReminderStart')}</AppText>
          <AppText style={{ fontWeight: '700' }}>{formatMinutesOfDay(prefs.startMinutes)}</AppText>
        </Pressable>
        <Pressable
          onPress={() => setPicking('end')}
          style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.md, flex: 1, padding: theme.spacing.md }}
        >
          <AppText tone="muted" variant="caption">{t('nutrition.waterReminderEnd')}</AppText>
          <AppText style={{ fontWeight: '700' }}>{formatMinutesOfDay(prefs.endMinutes)}</AppText>
        </Pressable>
      </View>
      {picking ? (
        <DateTimePicker
          display={Platform.OS === 'ios' ? 'spinner' : 'default'}
          mode="time"
          onChange={(event, date) => onTimePicked(picking, event, date)}
          value={minutesToDate(picking === 'start' ? prefs.startMinutes : prefs.endMinutes)}
        />
      ) : null}
      {Platform.OS === 'ios' && picking ? (
        <AppButton label={t('common.save')} onPress={() => setPicking(null)} variant="secondary" />
      ) : null}

      <AppText variant="caption">{t('nutrition.waterReminderDays')}</AppText>
      <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
        {waterReminderWeekdays.map((day) => {
          const selected = prefs.days.includes(day);
          return (
            <Pressable
              key={day}
              onPress={() => toggleDay(day)}
              style={{
                backgroundColor: selected ? theme.colors.accent : theme.colors.surfaceMuted,
                borderRadius: theme.radius.pill,
                minWidth: 44,
                paddingHorizontal: theme.spacing.sm,
                paddingVertical: theme.spacing.sm,
              }}
            >
              <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text, fontWeight: '600', textAlign: 'center' }}>
                {t(`nutrition.waterReminderDay.${dayLabels[day]}`)}
              </AppText>
            </Pressable>
          );
        })}
      </View>

      <Pressable
        onPress={() => onPersist({ ...prefs, soundEnabled: !prefs.soundEnabled })}
        style={{ minHeight: theme.control.minTouch, justifyContent: 'center' }}
      >
        <AppText tone={prefs.soundEnabled ? 'accent' : 'muted'}>{t('nutrition.waterReminderSound')}</AppText>
      </Pressable>
      <Pressable
        onPress={() => onPersist({ ...prefs, vibrationEnabled: !prefs.vibrationEnabled })}
        style={{ minHeight: theme.control.minTouch, justifyContent: 'center' }}
      >
        <AppText tone={prefs.vibrationEnabled ? 'accent' : 'muted'}>{t('nutrition.waterReminderVibration')}</AppText>
      </Pressable>

      <AppText variant="caption">{t('nutrition.waterReminderSnooze')}</AppText>
      <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
        {waterReminderSnoozeOptions.map((minutes) => {
          const selected = prefs.snoozeMinutes === minutes;
          return (
            <Pressable
              key={minutes}
              onPress={() => onPersist({ ...prefs, snoozeMinutes: minutes })}
              style={{
                backgroundColor: selected ? theme.colors.accent : theme.colors.surfaceMuted,
                borderRadius: theme.radius.pill,
                paddingHorizontal: theme.spacing.md,
                paddingVertical: theme.spacing.sm,
              }}
            >
              <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text, fontWeight: '600' }}>
                {t('nutrition.waterReminderSnoozeMinutes', { count: minutes })}
              </AppText>
            </Pressable>
          );
        })}
      </View>

      <View style={{ gap: theme.spacing.sm }}>
        <AppButton
          disabled={busy}
          label={t('nutrition.waterReminderTest')}
          loading={busy}
          onPress={() => {
            void scheduleTestReminder(prefs).then((result) => {
              if (result.ok) {
                onMessage(t('nutrition.waterReminderTestScheduled'));
              } else {
                onError(t('nutrition.waterReminderPermissionDenied'));
              }
            });
          }}
          variant="secondary"
        />
        <AppButton
          disabled={busy}
          label={t('nutrition.waterReminderSnoozeNow')}
          onPress={() => {
            void scheduleSnooze(prefs.snoozeMinutes, prefs).then((result) => {
              if (result.ok) {
                onMessage(t('nutrition.waterReminderSnoozeScheduled', { count: prefs.snoozeMinutes }));
              } else {
                onError(t('nutrition.waterReminderPermissionDenied'));
              }
            });
          }}
          variant="secondary"
        />
      </View>
    </>
  );
}
