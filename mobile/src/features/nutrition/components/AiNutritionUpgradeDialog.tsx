import { Modal, Pressable, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { FoodCategoryIcon, type FoodIconKind } from './FoodCategoryIcon';

export function AiNutritionUpgradeDialog({
  visible,
  onClose,
  onBuyPlan,
  title,
  message,
  icon = 'scan',
}: {
  visible: boolean;
  onClose: () => void;
  onBuyPlan: () => void;
  title?: string;
  message?: string;
  icon?: FoodIconKind;
}) {
  const theme = useTheme();
  const { t } = useTranslation();
  const insets = useSafeAreaInsets();

  return (
    <Modal animationType="slide" onRequestClose={onClose} transparent visible={visible}>
      <Pressable
        accessibilityLabel={t('common.cancel')}
        onPress={onClose}
        style={{ backgroundColor: theme.colors.overlay, flex: 1, justifyContent: 'flex-end' }}
      >
        <Pressable
          accessibilityRole="summary"
          onPress={(event) => event.stopPropagation()}
          style={[
            theme.shadow,
            {
              backgroundColor: theme.colors.surface,
              borderColor: theme.colors.border,
              borderTopLeftRadius: theme.radius.lg,
              borderTopRightRadius: theme.radius.lg,
              borderTopWidth: 1,
              gap: theme.spacing.lg,
              paddingBottom: Math.max(insets.bottom, theme.spacing.lg),
              paddingHorizontal: theme.spacing.xl,
              paddingTop: theme.spacing.lg,
            },
          ]}
        >
          <View
            style={{
              alignSelf: 'center',
              backgroundColor: theme.colors.border,
              borderRadius: theme.radius.pill,
              height: 4,
              marginBottom: theme.spacing.xs,
              width: 40,
            }}
          />

          <View style={{ alignItems: 'center', gap: theme.spacing.md }}>
            <FoodCategoryIcon kind={icon} size="lg" />
            <AppText style={{ textAlign: 'center' }} variant="title">
              {title ?? t('nutrition.aiFoodScan')}
            </AppText>
            <AppText style={{ textAlign: 'center' }} tone="muted">
              {message ?? t('nutrition.scanRequiresSubscription')}
            </AppText>
          </View>

          <View style={{ gap: theme.spacing.sm }}>
            <AppButton
              label={t('nutrition.buyGrowFitPlan')}
              onPress={() => {
                onClose();
                onBuyPlan();
              }}
            />
            <AppButton label={t('common.cancel')} onPress={onClose} variant="secondary" />
          </View>
        </Pressable>
      </Pressable>
    </Modal>
  );
}
