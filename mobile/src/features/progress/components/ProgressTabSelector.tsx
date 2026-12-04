import { Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import type { ProgressTab } from '../progressMath';

type Option = { id: ProgressTab; label: string };

export function ProgressTabSelector({ options, value, onChange }: { options: Option[]; value: ProgressTab; onChange: (tab: ProgressTab) => void }) {
  const theme = useTheme();
  return (
    <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.pill, flexDirection: 'row', padding: 4 }}>
      {options.map((option) => {
        const selected = option.id === value;
        return (
          <Pressable
            accessibilityRole="tab"
            accessibilityState={{ selected }}
            key={option.id}
            onPress={() => onChange(option.id)}
            style={{
              alignItems: 'center',
              backgroundColor: selected ? theme.colors.accent : 'transparent',
              borderRadius: theme.radius.pill,
              flex: 1,
              justifyContent: 'center',
              minHeight: 36,
              paddingHorizontal: theme.spacing.xs,
            }}
          >
            <AppText numberOfLines={1} style={{ color: selected ? theme.colors.onAccent : theme.colors.text, fontSize: 12, fontWeight: '700' }}>
              {option.label}
            </AppText>
          </Pressable>
        );
      })}
    </View>
  );
}
