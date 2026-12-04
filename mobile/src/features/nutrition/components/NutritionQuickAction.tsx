import { Pressable } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { FoodCategoryIcon, type FoodIconKind } from './FoodCategoryIcon';

export function NutritionQuickAction({
  label,
  icon,
  primary,
  onPress,
}: {
  label: string;
  icon: FoodIconKind;
  primary?: boolean;
  onPress: () => void;
}) {
  const theme = useTheme();
  return (
    <Pressable
      accessibilityLabel={label}
      accessibilityRole="button"
      onPress={onPress}
      style={{
        alignItems: 'center',
        backgroundColor: primary ? theme.colors.accent : theme.colors.surface,
        borderColor: theme.colors.border,
        borderRadius: theme.radius.lg,
        borderWidth: primary ? 0 : 1,
        flexBasis: '30%',
        flexGrow: 1,
        gap: theme.spacing.sm,
        maxWidth: '32%',
        minHeight: 88,
        paddingHorizontal: theme.spacing.sm,
        paddingVertical: theme.spacing.md,
      }}
    >
      <FoodCategoryIcon accent={primary} kind={icon} size="md" />
      <AppText numberOfLines={2} style={{ color: primary ? theme.colors.onAccent : theme.colors.text, fontSize: 12, fontWeight: '600', textAlign: 'center' }}>
        {label}
      </AppText>
    </Pressable>
  );
}
