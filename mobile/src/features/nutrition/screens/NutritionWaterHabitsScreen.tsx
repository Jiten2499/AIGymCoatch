import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, RefreshControl, ScrollView, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useCreateWaterLog, useDeleteWaterLog, useHabits, useSetHabit, useWaterLogs } from '../api/queries';
import { WaterRemindersCard } from '../components/WaterRemindersCard';
import { localDate } from '../dates';

export function NutritionWaterHabitsScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const today = localDate();
  const water = useWaterLogs(today);
  const habits = useHabits(today);
  const createWater = useCreateWaterLog();
  const deleteWater = useDeleteWaterLog();
  const setHabit = useSetHabit();
  const [custom, setCustom] = useState('');
  const consumed = water.data?.consumedMl ?? 0;
  const target = water.data?.targetMl ?? 3000;
  const ratio = target > 0 ? Math.min(1, consumed / target) : 0;

  return (
    <FeatureGate code={featureCodes.nutrition}>
      <ScreenState
        error={(water.error || habits.error) ? errorText(water.error ?? habits.error, t('common.offline')) : null}
        loading={(water.isLoading || habits.isLoading) && !water.data}
        onRetry={() => { void water.refetch(); void habits.refetch(); }}
      >
        <ScrollView
          contentContainerStyle={{ gap: 16, padding: 20 }}
          refreshControl={<RefreshControl refreshing={water.isRefetching || habits.isRefetching} onRefresh={() => { void water.refetch(); void habits.refetch(); }} />}
        >
          <AppText variant="title">{t('nutrition.waterHabits')}</AppText>
          <View style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: 16, borderWidth: 1, gap: 12, padding: 16 }}>
            <AppText variant="label">{(consumed / 1000).toFixed(1)} L / {(target / 1000).toFixed(1)} L</AppText>
            <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: 999, height: 10, overflow: 'hidden' }}>
              <View style={{ backgroundColor: theme.colors.accent, height: '100%', width: `${ratio * 100}%` }} />
            </View>
            <AppText tone="muted">{t('nutrition.waterTargetNote')}</AppText>
            <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 8 }}>
              {[250, 500, 750].map((amount) => (
                <Pressable
                  key={amount}
                  onPress={() => createWater.mutate({ logDate: today, amountMillilitres: amount })}
                  style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: 999, paddingHorizontal: 14, paddingVertical: 10 }}
                >
                  <AppText>+{amount} ml</AppText>
                </Pressable>
              ))}
            </View>
            <AppTextInput keyboardType="number-pad" onChangeText={setCustom} placeholder={t('nutrition.customWater')} value={custom} />
            <AppButton
              label={t('nutrition.addWater')}
              loading={createWater.isPending}
              onPress={() => {
                const amount = Number(custom);
                if (!Number.isFinite(amount) || amount <= 0) return;
                createWater.mutate({ logDate: today, amountMillilitres: amount }, { onSuccess: () => setCustom('') });
              }}
              variant="secondary"
            />
            {(water.data?.entries ?? []).map((entry) => (
              <Pressable key={entry.id} onPress={() => deleteWater.mutate(entry.id)} style={{ flexDirection: 'row', justifyContent: 'space-between' }}>
                <AppText>{entry.amountMillilitres} ml</AppText>
                <AppText tone="danger">{t('nutrition.removeEntry')}</AppText>
              </Pressable>
            ))}
          </View>

          <WaterRemindersCard />

          <View style={{ gap: 10 }}>
            <AppText variant="label">{t('nutrition.habitsTitle')}</AppText>
            {(habits.data ?? []).map((habit) => (
              <Pressable
                key={habit.habitId}
                onPress={() => setHabit.mutate({ habitId: habit.habitId, logDate: today, isCompleted: !habit.isCompleted })}
                style={{ alignItems: 'center', backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: 14, borderWidth: 1, flexDirection: 'row', gap: 12, padding: 14 }}
              >
                <AppText style={{ color: habit.isCompleted ? theme.colors.accent : theme.colors.muted, fontSize: 18 }}>{habit.isCompleted ? '☑' : '☐'}</AppText>
                <View style={{ flex: 1, gap: 2 }}>
                  <AppText variant="label">{habit.name}</AppText>
                  {habit.description ? <AppText tone="muted">{habit.description}</AppText> : null}
                </View>
              </Pressable>
            ))}
          </View>
        </ScrollView>
      </ScreenState>
    </FeatureGate>
  );
}
