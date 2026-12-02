import { Image, View } from 'react-native';
import Svg, { Path } from 'react-native-svg';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../app/providers/ThemeProvider';
import { AppText } from '../../components/ui/AppText';
import { muscleGroupById } from './catalog';
import { muscleGroupImage } from './images';

type IllustrationMode = 'primary' | 'secondary';
type IllustrationSize = 'compact' | 'full';

type MuscleGroupIllustrationProps = {
  muscleGroupId: string;
  mode: IllustrationMode;
  size?: IllustrationSize;
};

function PlaceholderGlyph({ color }: { color: string }) {
  return (
    <Svg height={28} viewBox="0 0 24 24" width={28}>
      <Path d="M6 8v8M18 8v8M4 10v4M20 10v4M6 12h12" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
    </Svg>
  );
}

export function MuscleGroupIllustration({ muscleGroupId, mode, size }: MuscleGroupIllustrationProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const group = muscleGroupById(muscleGroupId);
  const source = group ? muscleGroupImage(group.id) : undefined;
  const resolvedSize = size ?? (mode === 'primary' ? 'full' : 'compact');
  const frame = resolvedSize === 'full'
    ? { width: '100%' as const, aspectRatio: 1, maxHeight: 220 }
    : { height: 64, width: 64 };
  const label = group?.displayName ?? t('journey.muscleTargetFallback');

  return (
    <View
      accessibilityLabel={label}
      accessible
      style={{
        alignItems: 'center',
        backgroundColor: theme.colors.surface,
        borderRadius: theme.radius.md,
        padding: theme.spacing.xs,
      }}
    >
      {source != null ? (
        <Image accessibilityIgnoresInvertColors resizeMode="contain" source={source} style={frame} />
      ) : (
        <View style={[{ alignItems: 'center', justifyContent: 'center' }, resolvedSize === 'full' ? { aspectRatio: 1, maxHeight: 160, width: '100%' } : { height: 64, width: 64 }]}>
          <PlaceholderGlyph color={theme.colors.accent} />
        </View>
      )}
      <AppText tone={mode === 'primary' ? 'default' : 'muted'} variant="caption">{label}</AppText>
    </View>
  );
}
