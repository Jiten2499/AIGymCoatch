import { Pressable, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import type { ProgressRange } from '../progressMath';

const ranges: ProgressRange[] = ['week', 'month', 'quarter'];

export function RangeChips({ value, onChange }: { value: ProgressRange; onChange: (range: ProgressRange) => void }) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <View style={{ alignSelf: 'flex-start', backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.pill, flexDirection: 'row', padding: 3 }}>
      {ranges.map((item) => {
        const selected = item === value;
        return (
          <Pressable
            key={item}
            onPress={() => onChange(item)}
            style={{
              backgroundColor: selected ? theme.colors.accent : 'transparent',
              borderRadius: theme.radius.pill,
              paddingHorizontal: theme.spacing.md,
              paddingVertical: theme.spacing.sm,
            }}
          >
            <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text, fontWeight: '600' }} variant="caption">
              {t(`journey.range.${item}`)}
            </AppText>
          </Pressable>
        );
      })}
    </View>
  );
}
