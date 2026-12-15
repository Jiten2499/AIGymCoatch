import Svg, { Path } from 'react-native-svg';

/** Small "sparkles" mark that flags an action as AI powered. */
export function AiSparkIcon({ color, size = 18 }: { color: string; size?: number }) {
  return (
    <Svg fill="none" height={size} viewBox="0 0 24 24" width={size}>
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
      <Path d="M6.5 14.5 7 16 8.5 16.5 7 17 6.5 18.5 6 17 4.5 16.5 6 16 6.5 14.5Z" fill={color} />
    </Svg>
  );
}
