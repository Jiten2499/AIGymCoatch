import { Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { FoodCategoryIcon, type FoodIconKind } from './FoodCategoryIcon';

export function FoodListItem({
  name,
  subtitle,
  macros,
  icon = 'grain',
  onAdd,
  addLabel,
}: {
  name: string;
  subtitle: string;
  macros: string;
  icon?: FoodIconKind;
  onAdd: () => void;
  addLabel: string;
}) {
  const theme = useTheme();
  return (
    <View
      style={{
        alignItems: 'center',
        backgroundColor: theme.colors.surface,
        borderColor: theme.colors.border,
        borderRadius: theme.radius.lg,
        borderWidth: 1,
        flexDirection: 'row',
        gap: theme.spacing.md,
        padding: theme.spacing.md,
      }}
    >
      <FoodCategoryIcon kind={icon} size="md" />
      <View style={{ flex: 1, gap: 2, minWidth: 0 }}>
        <AppText numberOfLines={1} style={{ fontWeight: '600' }} variant="label">{name}</AppText>
        <AppText numberOfLines={1} tone="muted" variant="caption">{subtitle}</AppText>
        <AppText numberOfLines={1} tone="muted" variant="caption">{macros}</AppText>
      </View>
      <Pressable
        accessibilityLabel={addLabel}
        accessibilityRole="button"
        onPress={onAdd}
        style={{ alignItems: 'center', backgroundColor: theme.colors.accent, borderRadius: 999, height: 36, justifyContent: 'center', width: 36 }}
      >
        <AppText style={{ color: theme.colors.onAccent, fontSize: 22, fontWeight: '700', lineHeight: 24 }}>+</AppText>
      </Pressable>
    </View>
  );
}
