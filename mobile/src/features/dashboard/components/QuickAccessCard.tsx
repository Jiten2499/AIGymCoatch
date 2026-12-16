import type { ReactNode } from 'react';
import { Pressable, View } from 'react-native';
import Svg, { Path } from 'react-native-svg';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';

type QuickAccessItem = {
  key: 'assessment' | 'progress' | 'nutrition' | 'history' | 'muscle';
  title: string;
  subtitle: string;
  onPress: () => void;
  icon: (color: string) => ReactNode;
};

type QuickAccessCardProps = {
  onAssessment: () => void;
  onProgress: () => void;
  onNutrition: () => void;
  onHistory: () => void;
  onMuscle: () => void;
};

function AssessmentIcon({ color }: { color: string }) {
  return (
    <Svg height={22} viewBox="0 0 24 24" width={22}>
      <Path d="M9 4h6a1 1 0 0 1 1 1v1H8V5a1 1 0 0 1 1-1M8 6H6v14h12V6h-2M9 12h6M9 16h4" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
    </Svg>
  );
}

function ProgressIcon({ color }: { color: string }) {
  return (
    <Svg height={22} viewBox="0 0 24 24" width={22}>
      <Path d="M4 19V5M4 19h16M8 16v-5M12 16V8M16 16v-3" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
    </Svg>
  );
}

function NutritionIcon({ color }: { color: string }) {
  return (
    <Svg height={22} viewBox="0 0 24 24" width={22}>
      <Path d="M12 21c-4 0-7-3.2-7-7.5C5 8 9 3 12 3s7 5 7 10.5C19 17.8 16 21 12 21z" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
      <Path d="M12 3c1.2 2.4 1.5 4.5 1.5 7" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
    </Svg>
  );
}

function MuscleIcon({ color }: { color: string }) {
  return (
    <Svg height={22} viewBox="0 0 24 24" width={22}>
      <Path d="M12 4a2 2 0 1 1 0 4 2 2 0 0 1 0-4M8 9.5h8l1.5 2.5H18l-1 8h-3l-.5-4h-3L10 20H7l-1-8h.5L8 9.5z" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.6} />
    </Svg>
  );
}

function HistoryIcon({ color }: { color: string }) {
  return (
    <Svg height={22} viewBox="0 0 24 24" width={22}>
      <Path d="M4 6h16v14H4zM8 4v4M16 4v4M4 10h16" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
    </Svg>
  );
}

function Tile({ title, subtitle, onPress, icon }: Omit<QuickAccessItem, 'key'>) {
  const theme = useTheme();
  return (
    <Pressable
      accessibilityLabel={title}
      accessibilityRole="button"
      onPress={onPress}
      style={{
        backgroundColor: theme.colors.surface,
        borderRadius: theme.radius.md,
        flexBasis: '47%',
        flexGrow: 1,
        gap: theme.spacing.xs,
        minWidth: '42%',
        padding: theme.spacing.md,
      }}
    >
      {icon(theme.colors.accent)}
      <AppText variant="label">{title}</AppText>
      <AppText tone="muted" variant="caption">{subtitle}</AppText>
    </Pressable>
  );
}

export function QuickAccessCard({ onAssessment, onProgress, onNutrition, onHistory, onMuscle }: QuickAccessCardProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const features = useWorkspaceFeatures();

  const items: QuickAccessItem[] = [
    {
      key: 'assessment',
      title: t('journey.quickAssessment'),
      subtitle: t('journey.quickAssessmentHint'),
      onPress: onAssessment,
      icon: (color) => <AssessmentIcon color={color} />,
    },
    {
      key: 'progress',
      title: t('journey.quickProgress'),
      subtitle: t('journey.quickProgressHint'),
      onPress: onProgress,
      icon: (color) => <ProgressIcon color={color} />,
    },
    {
      key: 'nutrition',
      title: t('journey.quickNutrition'),
      subtitle: t('journey.quickNutritionHint'),
      onPress: onNutrition,
      icon: (color) => <NutritionIcon color={color} />,
    },
    {
      key: 'history',
      title: t('journey.quickHistory'),
      subtitle: t('journey.quickHistoryHint'),
      onPress: onHistory,
      icon: (color) => <HistoryIcon color={color} />,
    },
  ];
  if (features.data?.[featureCodes.muscleWorkout] === true) {
    items.push({
      key: 'muscle',
      title: t('muscleWorkout.entry'),
      subtitle: t('journey.quickMuscleHint'),
      onPress: onMuscle,
      icon: (color) => <MuscleIcon color={color} />,
    });
  }

  return (
    <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.accent, gap: theme.spacing.md }}>
      <AppText variant="title">{t('journey.quickAccess')}</AppText>
      <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm, justifyContent: 'space-between' }}>
        {items.map((item) => (
          <Tile key={item.key} icon={item.icon} onPress={item.onPress} subtitle={item.subtitle} title={item.title} />
        ))}
      </View>
    </AppCard>
  );
}
