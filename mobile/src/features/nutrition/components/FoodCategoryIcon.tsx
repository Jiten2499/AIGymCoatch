import { View } from 'react-native';
import Svg, { Circle, Path, Rect } from 'react-native-svg';
import { useTheme } from '../../../app/providers/ThemeProvider';

export type FoodIconKind = 'meal' | 'protein' | 'carbs' | 'fat' | 'calories' | 'search' | 'barcode' | 'quick' | 'foods' | 'plan' | 'recipes' | 'water' | 'progress' | 'ai' | 'grain' | 'dairy' | 'veg' | 'scan';

const sizeMap = { sm: 28, md: 40, lg: 64 } as const;

export function FoodCategoryIcon({
  kind,
  size = 'md',
  accent,
  bare,
  color,
}: {
  kind: FoodIconKind;
  size?: keyof typeof sizeMap;
  accent?: boolean;
  bare?: boolean;
  color?: string;
}) {
  const theme = useTheme();
  const px = sizeMap[size];
  const fg = color ?? (accent ? theme.colors.onAccent : theme.colors.accent);
  const bg = accent ? theme.colors.accent : theme.colors.surfaceMuted;
  const svg = (
    <Svg fill="none" height={bare ? px * 0.72 : px * 0.55} viewBox="0 0 24 24" width={bare ? px * 0.72 : px * 0.55}>
      {glyph(kind, fg)}
    </Svg>
  );
  if (bare) {
    return svg;
  }
  return (
    <View style={{ alignItems: 'center', backgroundColor: bg, borderRadius: px / 2.5, height: px, justifyContent: 'center', width: px }}>
      {svg}
    </View>
  );
}

function glyph(kind: FoodIconKind, color: string) {
  switch (kind) {
    case 'protein':
      return <Path d="M6 8c0-2 2-4 6-4s6 2 6 4v10H6V8Z" stroke={color} strokeWidth={2} />;
    case 'carbs':
      return <Path d="M4 18c2-6 4-10 8-10s6 4 8 10" stroke={color} strokeLinecap="round" strokeWidth={2} />;
    case 'fat':
      return <Path d="M12 3c3 4 6 7 6 11a6 6 0 1 1-12 0c0-4 3-7 6-11Z" stroke={color} strokeWidth={2} />;
    case 'calories':
      return <Path d="M13 2 6 13h5l-1 9 8-12h-5l0-8Z" stroke={color} strokeLinejoin="round" strokeWidth={2} />;
    case 'search':
      return (
        <>
          <Circle cx={11} cy={11} r={6} stroke={color} strokeWidth={2} />
          <Path d="M20 20l-4-4" stroke={color} strokeLinecap="round" strokeWidth={2} />
        </>
      );
    case 'barcode':
      return (
        <>
          <Rect height={14} rx={1} stroke={color} strokeWidth={2} width={16} x={4} y={5} />
          <Path d="M8 8v8M11 8v8M14 8v8M17 8v8" stroke={color} strokeWidth={1.5} />
        </>
      );
    case 'scan':
      return (
        <>
          <Rect height={14} rx={2} stroke={color} strokeWidth={2} width={14} x={5} y={5} />
          <Circle cx={12} cy={12} r={3} stroke={color} strokeWidth={2} />
        </>
      );
    case 'quick':
      return <Path d="M13 2 6 13h5l-1 9 8-12h-5Z" stroke={color} strokeLinejoin="round" strokeWidth={2} />;
    case 'foods':
      return <Path d="M7 4v16M12 4v16M17 7v10" stroke={color} strokeLinecap="round" strokeWidth={2} />;
    case 'plan':
      return <Path d="M8 4h8v4H8V4Zm-2 6h12v10H6V10Z" stroke={color} strokeWidth={2} />;
    case 'recipes':
      return <Path d="M6 4h9l3 3v13H6V4Z" stroke={color} strokeWidth={2} />;
    case 'water':
      return <Path d="M12 3c3 4 6 7 6 11a6 6 0 0 1-12 0c0-4 3-7 6-11Z" stroke={color} strokeWidth={2} />;
    case 'progress':
      return <Path d="M4 18V10M10 18V6M16 18v-8M20 18H3" stroke={color} strokeLinecap="round" strokeWidth={2} />;
    case 'ai':
      return (
        <>
          <Path
            d="M11 3.5 12.4 8.6 17.5 10 12.4 11.4 11 16.5 9.6 11.4 4.5 10 9.6 8.6 11 3.5Z"
            fill={color}
            stroke={color}
            strokeLinejoin="round"
            strokeWidth={1.2}
          />
          <Path
            d="M17.2 13.2 18 15.4 20.2 16.2 18 17 17.2 19.2 16.4 17 14.2 16.2 16.4 15.4 17.2 13.2Z"
            fill={color}
            stroke={color}
            strokeLinejoin="round"
            strokeWidth={1}
          />
          <Path
            d="M6.5 14.5 7 16 8.5 16.5 7 17 6.5 18.5 6 17 4.5 16.5 6 16 6.5 14.5Z"
            fill={color}
          />
        </>
      );
    case 'grain':
      return <Path d="M12 20V8M12 8c-3 0-5 2-5 5M12 8c3 0 5 2 5 5" stroke={color} strokeWidth={2} />;
    case 'dairy':
      return <Path d="M8 8h8l1 12H7L8 8Zm2-4h4l1 4H9l1-4Z" stroke={color} strokeWidth={2} />;
    case 'veg':
      return <Path d="M12 21c0-6 4-9 4-13a4 4 0 0 0-8 0c0 4 4 7 4 13Z" stroke={color} strokeWidth={2} />;
    case 'meal':
    default:
      return <Path d="M7 3v10a2 2 0 0 0 4 0V3M17 3v18" stroke={color} strokeLinecap="round" strokeWidth={2} />;
  }
}
