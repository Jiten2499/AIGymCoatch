import { Image, View } from 'react-native';
import Svg, { Path } from 'react-native-svg';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { muscleGroupById } from '../../muscles/catalog';
import { muscleGroupImage } from '../../muscles/images';
import { resolveExerciseMuscles, type MuscleTargetExercise } from '../../muscles/resolveMuscles';

const SIZE = 68;

function FallbackGlyph({ color }: { color: string }) {
  return (
    <Svg height={26} viewBox="0 0 24 24" width={26}>
      <Path d="M6 8v8M18 8v8M4 10v4M20 10v4M6 12h12" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
    </Svg>
  );
}

export function MuscleGroupThumbnail({ exercise, label }: { exercise?: MuscleTargetExercise | null; label?: string | null }) {
  const theme = useTheme();
  const targets = exercise ? resolveExerciseMuscles(exercise) : null;
  const muscleId = targets?.primary[0] ?? null;
  const group = muscleId ? muscleGroupById(muscleId) : null;
  const source = group ? muscleGroupImage(group.id) : undefined;
  const accessibilityLabel = group?.displayName ?? label ?? 'Exercise';

  return (
    <View
      accessibilityLabel={accessibilityLabel}
      accessible
      style={{
        alignItems: 'center',
        backgroundColor: theme.colors.surface,
        borderRadius: theme.radius.md,
        height: SIZE,
        justifyContent: 'center',
        overflow: 'hidden',
        width: SIZE,
      }}
    >
      {source != null ? (
        <Image accessibilityIgnoresInvertColors resizeMode="contain" source={source} style={{ height: SIZE - 10, width: SIZE - 10 }} />
      ) : (
        <FallbackGlyph color={theme.colors.accent} />
      )}
    </View>
  );
}
