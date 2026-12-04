import { useState } from 'react';
import { Modal, Pressable, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { mealTypes, type MealType } from '../types';
import { FoodCategoryIcon } from './FoodCategoryIcon';

export function MealSelector({
  value,
  label,
  selectLabel,
  onChange,
  mealLabel,
}: {
  value: MealType | '';
  label: string;
  selectLabel: string;
  onChange: (value: MealType) => void;
  mealLabel: (meal: MealType) => string;
}) {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  const [open, setOpen] = useState(false);

  return (
    <>
      <AppText tone="muted" variant="caption">{label}</AppText>
      <Pressable
        accessibilityLabel={value ? mealLabel(value as MealType) : selectLabel}
        accessibilityRole="button"
        onPress={() => setOpen(true)}
        style={{
          alignItems: 'center',
          backgroundColor: theme.colors.surface,
          borderColor: theme.colors.border,
          borderRadius: theme.radius.lg,
          borderWidth: 1,
          flexDirection: 'row',
          gap: theme.spacing.md,
          minHeight: theme.control.minTouch,
          paddingHorizontal: theme.spacing.md,
          paddingVertical: theme.spacing.sm,
        }}
      >
        <FoodCategoryIcon kind="meal" size="sm" />
        <AppText style={{ flex: 1, fontWeight: '600' }}>{value ? mealLabel(value) : selectLabel}</AppText>
        <AppText tone="muted">▾</AppText>
      </Pressable>

      <Modal animationType="slide" onRequestClose={() => setOpen(false)} transparent visible={open}>
        <Pressable onPress={() => setOpen(false)} style={{ backgroundColor: theme.colors.overlay, flex: 1, justifyContent: 'flex-end' }}>
          <Pressable
            onPress={(event) => event.stopPropagation()}
            style={{
              backgroundColor: theme.colors.surface,
              borderTopLeftRadius: theme.radius.lg,
              borderTopRightRadius: theme.radius.lg,
              gap: theme.spacing.sm,
              paddingBottom: Math.max(insets.bottom, theme.spacing.lg),
              paddingHorizontal: theme.spacing.xl,
              paddingTop: theme.spacing.lg,
            }}
          >
            <AppText variant="label">{selectLabel}</AppText>
            {mealTypes.map((meal) => {
              const selected = meal === value;
              return (
                <Pressable
                  key={meal}
                  accessibilityRole="button"
                  accessibilityState={{ selected }}
                  onPress={() => { onChange(meal); setOpen(false); }}
                  style={{
                    alignItems: 'center',
                    backgroundColor: selected ? theme.colors.accent : theme.colors.surfaceMuted,
                    borderRadius: theme.radius.md,
                    flexDirection: 'row',
                    gap: theme.spacing.md,
                    minHeight: theme.control.minTouch,
                    paddingHorizontal: theme.spacing.md,
                  }}
                >
                  <FoodCategoryIcon accent={selected} kind="meal" size="sm" />
                  <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text, fontWeight: '600' }}>{mealLabel(meal)}</AppText>
                </Pressable>
              );
            })}
          </Pressable>
        </Pressable>
      </Modal>
    </>
  );
}
