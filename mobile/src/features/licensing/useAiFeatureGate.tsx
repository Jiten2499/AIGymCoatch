import { useNavigation } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useCallback, useState, type ReactElement } from 'react';
import type { AppStackParamList } from '../../app/navigation/types';
import { isFeatureEnabled } from '../../constants/access';
import { useSessionStore } from '../../store/sessionStore';
import { AiNutritionUpgradeDialog } from '../nutrition/components/AiNutritionUpgradeDialog';
import type { FoodIconKind } from '../nutrition/components/FoodCategoryIcon';
import { useWorkspaceFeatures } from './api/featureQuery';

type Copy = { title: string; message: string; icon?: FoodIconKind };

/**
 * Keeps AI entry points visible for everyone. In a personal (GrowFit) workspace without the feature,
 * `guard(action)` opens the subscription dialog instead of running `action`. Everywhere else the action
 * runs and the destination screen applies its own license messaging.
 */
export function useAiFeatureGate(code: string, copy: Copy): { guard: (action: () => void) => () => void; dialog: ReactElement; locked: boolean } {
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const features = useWorkspaceFeatures();
  const tenantType = useSessionStore((state) => state.currentTenant?.type ?? '');
  const personal = tenantType === 'Platform' || tenantType === 'Personal';
  const [visible, setVisible] = useState(false);
  const locked = personal && features.data !== undefined && !isFeatureEnabled(features.data, code);

  const guard = useCallback((action: () => void) => () => {
    if (locked) {
      setVisible(true);
      return;
    }
    action();
  }, [locked]);

  const dialog = (
    <AiNutritionUpgradeDialog
      icon={copy.icon ?? 'ai'}
      message={copy.message}
      onBuyPlan={() => navigation.navigate('PersonalPlans')}
      onClose={() => setVisible(false)}
      title={copy.title}
      visible={visible}
    />
  );

  return { guard, dialog, locked };
}
