import { useNavigation } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { FoodCategoryIcon } from '../components/FoodCategoryIcon';

export function FoodBarcodeScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  return (
    <FeatureGate code={featureCodes.nutrition}>
      <View style={{ alignItems: 'center', backgroundColor: theme.colors.background, flex: 1, gap: theme.spacing.lg, justifyContent: 'center', padding: theme.spacing.xl }}>
        <FoodCategoryIcon kind="barcode" size="lg" />
        <AppText style={{ textAlign: 'center' }} tone="muted">{t('nutrition.barcodeUnavailable')}</AppText>
        <AppButton label={t('nutrition.useQuickAdd')} onPress={() => navigation.navigate('LogMeal', {})} />
      </View>
    </FeatureGate>
  );
}
