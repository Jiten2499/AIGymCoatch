import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, useWindowDimensions, View } from 'react-native';
import Svg, { G, Path, Rect } from 'react-native-svg';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import type { MuscleGroupId } from '../../muscles/catalog';
import { anatomyCenterX, anatomyOutline, anatomyRegions, type AnatomyRegion } from '../muscleRegions';
import type { AnatomySex, AnatomyView } from '../vendor/musclemap/diagrams';

type Props = {
  view: AnatomyView;
  sex: AnatomySex;
  selected: readonly MuscleGroupId[];
  onToggle: (id: MuscleGroupId) => void;
};

const framedViewBox = '144 28 732 1506';
const frameWidth = 732;
const frameHeight = 1506;
const labelWidth = 62;

const selectedFill = '#C7FF4A';
const selectedStroke = '#1c2808';
const idleFill = '#b58374';
const idleStroke = '#4a342c';
const pressedFill = '#d4b2a4';
const quietFill = '#8d6f64';
const skinFill = '#d9c7b8';
const skinStroke = '#6e584c';

export function AnatomyMap({ view, sex, selected, onToggle }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const regions = anatomyRegions(sex, view);
  const outline = anatomyOutline(sex, view);
  const centerX = anatomyCenterX(sex, view);
  const selectedSet = new Set(selected);
  const [pressedKey, setPressedKey] = useState<string | null>(null);
  const [figureWidth, setFigureWidth] = useState(0);
  const window = useWindowDimensions();
  const width = figureWidth || Math.max(160, window.width - 148);
  const renderedHeight = Math.round(width * (frameHeight / frameWidth));
  const labels = view === 'front' ? withHipFlexors(uniqueMuscles(regions)) : uniqueMuscles(regions);

  const draw = (region: AnatomyRegion, highlighted: boolean) => {
    const interactive = region.muscleId !== null;
    const pressed = pressedKey === region.key;
    const name = regionName(t, region);
    return (
      <Path
        key={region.key}
        accessibilityLabel={interactive ? (highlighted ? t('muscleWorkout.selectedMuscle', { muscle: name }) : name) : undefined}
        accessible={interactive}
        d={region.d}
        fill={highlighted ? selectedFill : pressed ? pressedFill : interactive ? idleFill : quietFill}
        onPress={interactive && region.muscleId ? () => onToggle(region.muscleId as MuscleGroupId) : undefined}
        onPressIn={interactive ? () => setPressedKey(region.key) : undefined}
        onPressOut={interactive ? () => setPressedKey((current) => (current === region.key ? null : current)) : undefined}
        pointerEvents={interactive ? 'auto' : 'none'}
        stroke={highlighted ? selectedStroke : interactive ? idleStroke : '#5c463c'}
        strokeLinejoin="round"
        strokeWidth={highlighted ? 2.4 : 1.4}
        testID={region.testId}
      />
    );
  };

  const idle = regions.filter((region) => region.muscleId === null || !selectedSet.has(region.muscleId));
  const active = regions.filter((region) => region.muscleId !== null && selectedSet.has(region.muscleId));

  const columns = splitLabels(labels);

  return (
    <View style={{ backgroundColor: '#10211a', flexDirection: 'row' }}>
      <LabelColumn ids={columns.left} onToggle={onToggle} selected={selectedSet} theme={theme} t={t} view={view} />
      <View onLayout={(event) => setFigureWidth(event.nativeEvent.layout.width)} style={{ flex: 1 }}>
        <Svg accessibilityLabel={t(view === 'front' ? 'muscleWorkout.front' : 'muscleWorkout.back')} height={renderedHeight} viewBox={framedViewBox} width="100%">
          <Rect fill="#10211a" height={1536} testID="anatomy-surface" width={1024} />
          {outline.map((part, index) => (
            <Path d={part.d} fill={skinFill} key={`outline-${index}`} pointerEvents="none" stroke={skinStroke} strokeLinejoin="round" strokeWidth={1.6} transform={part.mirrored ? mirror(centerX) : undefined} />
          ))}
          <G>
            {idle.map((region) => draw(region, false))}
            {active.map((region) => draw(region, true))}
          </G>
        </Svg>
      </View>
      <LabelColumn ids={columns.right} onToggle={onToggle} selected={selectedSet} theme={theme} t={t} view={view} />
    </View>
  );
}

function LabelColumn({ ids, onToggle, selected, theme, t, view }: {
  ids: readonly MuscleGroupId[];
  onToggle: (id: MuscleGroupId) => void;
  selected: ReadonlySet<MuscleGroupId>;
  theme: ReturnType<typeof useTheme>;
  t: ReturnType<typeof useTranslation>['t'];
  view: AnatomyView;
}) {
  return (
    <View style={{ justifyContent: 'space-evenly', paddingVertical: theme.spacing.xs, width: labelWidth }}>
      {ids.map((id) => {
        const highlighted = selected.has(id);
        const name = id === 'shoulders' && view === 'back' ? t('muscleWorkout.muscle.rearDelts') : t(`muscleWorkout.muscle.${id}`);
        return (
          <Pressable
            accessibilityLabel={highlighted ? t('muscleWorkout.selectedMuscle', { muscle: name }) : name}
            accessibilityRole="button"
            key={id}
            onPress={() => onToggle(id)}
            style={{ alignItems: 'center', borderColor: highlighted ? selectedFill : theme.colors.border, borderRadius: theme.radius.sm, borderWidth: 1, marginHorizontal: 2, paddingHorizontal: 2, paddingVertical: theme.spacing.xs }}
            testID={`anatomy-label-${id}`}
          >
            <AppText numberOfLines={2} style={{ textAlign: 'center' }} tone={highlighted ? 'accent' : 'muted'} variant="label">{name}</AppText>
          </Pressable>
        );
      })}
    </View>
  );
}

function withHipFlexors(ids: MuscleGroupId[]): MuscleGroupId[] {
  if (ids.includes('hip_flexors')) return ids;
  const next = [...ids];
  const quadriceps = next.indexOf('quadriceps');
  next.splice(quadriceps + 1, 0, 'hip_flexors');
  return next;
}

const labelSide: Partial<Record<MuscleGroupId, 'left' | 'right'>> = {
  shoulders: 'left', chest: 'left', biceps: 'left', core_abs: 'left', quadriceps: 'left', hip_flexors: 'left', calves: 'left',
  lats: 'left', middle_back: 'left', lower_back: 'left', glutes: 'left',
  upper_back: 'right', triceps: 'right', forearms: 'right', obliques: 'right', adductors: 'right', abductors: 'right', hamstrings: 'right',
};

const labelRank: Partial<Record<MuscleGroupId, number>> = {
  upper_back: 0, shoulders: 1, chest: 2, lats: 2, biceps: 3, middle_back: 3, triceps: 4,
  core_abs: 5, obliques: 5, lower_back: 6, forearms: 6, hip_flexors: 7, glutes: 7,
  abductors: 8, adductors: 8, quadriceps: 9, hamstrings: 9, calves: 10,
};

function splitLabels(ids: readonly MuscleGroupId[]): { left: MuscleGroupId[]; right: MuscleGroupId[] } {
  const sort = (side: 'left' | 'right') => ids.filter((id) => (labelSide[id] ?? 'left') === side).sort((a, b) => (labelRank[a] ?? 0) - (labelRank[b] ?? 0));
  return { left: sort('left'), right: sort('right') };
}

function uniqueMuscles(regions: readonly AnatomyRegion[]): MuscleGroupId[] {
  const ids: MuscleGroupId[] = [];
  for (const region of regions) {
    if (region.muscleId && !ids.includes(region.muscleId)) ids.push(region.muscleId);
  }
  return ids;
}

function regionName(t: ReturnType<typeof useTranslation>['t'], region: AnatomyRegion): string {
  if (region.partId?.startsWith('SHOULDER_REAR')) return t('muscleWorkout.muscle.rearDelts');
  return t(`muscleWorkout.muscle.${region.muscleId}`);
}

function mirror(centerX: number): string {
  return `matrix(-1 0 0 1 ${centerX * 2} 0)`;
}
