import Svg, { Circle, Path } from 'react-native-svg';

type IconName = 'heart' | 'heartFill' | 'comment' | 'share' | 'clock' | 'dumbbell' | 'list' | 'layers' | 'check' | 'dots' | 'bell' | 'plus' | 'trophy' | 'target' | 'pencil' | 'image' | 'chevron' | 'community';

export function CommunityIcon({ name, color, size = 18 }: { name: IconName; color: string; size?: number }) {
  return (
    <Svg fill="none" height={size} viewBox="0 0 24 24" width={size}>
      {paths(name, color)}
    </Svg>
  );
}

function paths(name: IconName, color: string) {
  if (name === 'heart' || name === 'heartFill') {
    return <Path d="M12 20.2s-6.6-4.1-8.7-7.9C1.6 9.2 2.7 5.8 5.7 5c1.9-.5 3.6.2 4.6 1.7L12 8.6l1.7-1.9c1-1.5 2.7-2.2 4.6-1.7 3 .8 4.1 4.2 2.4 7.3-2.1 3.8-8.7 7.9-8.7 7.9Z" fill={name === 'heartFill' ? color : 'none'} stroke={color} strokeLinejoin="round" strokeWidth={1.7} />;
  }
  if (name === 'comment') {
    return <Path d="M6.2 6.2h11.6a2 2 0 0 1 2 2v6.4a2 2 0 0 1-2 2H10l-3.6 2.8v-2.8H6.2a2 2 0 0 1-2-2V8.2a2 2 0 0 1 2-2Z" stroke={color} strokeLinejoin="round" strokeWidth={1.7} />;
  }
  if (name === 'share') {
    return (
      <>
        <Circle cx="6.5" cy="12" r="2.1" stroke={color} strokeWidth={1.7} />
        <Circle cx="17.5" cy="6.5" r="2.1" stroke={color} strokeWidth={1.7} />
        <Circle cx="17.5" cy="17.5" r="2.1" stroke={color} strokeWidth={1.7} />
        <Path d="m8.4 11.1 7.2-3.4M8.4 12.9l7.2 3.4" stroke={color} strokeWidth={1.7} />
      </>
    );
  }
  if (name === 'clock') {
    return (
      <>
        <Circle cx="12" cy="12" r="7.2" stroke={color} strokeWidth={1.7} />
        <Path d="M12 8.5V12l2.6 1.8" stroke={color} strokeLinecap="round" strokeWidth={1.7} />
      </>
    );
  }
  if (name === 'dumbbell') {
    return <Path d="M4.5 9.2h2.4v5.6H4.5a1 1 0 0 1-1-1V10.2a1 1 0 0 1 1-1Zm12.6 0h2.4a1 1 0 0 1 1 1v3.6a1 1 0 0 1-1 1h-2.4V9.2ZM6.9 11h10.2v2H6.9v-2Z" fill={color} />;
  }
  if (name === 'list') {
    return <Path d="M8 7.5h10M8 12h10M8 16.5h10M5 7.5h.5M5 12h.5M5 16.5h.5" stroke={color} strokeLinecap="round" strokeWidth={1.7} />;
  }
  if (name === 'layers') {
    return <Path d="m12 5 8 4-8 4-8-4 8-4Zm-8 7 8 4 8-4M4 16l8 4 8-4" stroke={color} strokeLinejoin="round" strokeWidth={1.7} />;
  }
  if (name === 'check') {
    return <Path d="m6.5 12.2 3.2 3.3 7.8-8" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} />;
  }
  if (name === 'bell') {
    return <Path d="M6.5 16.5h11l-1.1-1.6V11a4.4 4.4 0 0 0-8.8 0v3.9L6.5 16.5Zm3.2 1.4a2.3 2.3 0 0 0 4.6 0" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.7} />;
  }
  if (name === 'plus') {
    return <Path d="M12 6.5v11M6.5 12h11" stroke={color} strokeLinecap="round" strokeWidth={2} />;
  }
  if (name === 'trophy') {
    return <Path d="M8 4.5h8v4.2a4 4 0 0 1-8 0V4.5ZM8 6.2H5.2v1.6A2.6 2.6 0 0 0 8 10.2M16 6.2h2.8v1.6A2.6 2.6 0 0 1 16 10.2M12 12.8V16M9 19.5h6" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.7} />;
  }
  if (name === 'target') {
    return (
      <>
        <Circle cx="12" cy="12" r="7.2" stroke={color} strokeWidth={1.7} />
        <Circle cx="12" cy="12" r="3.2" stroke={color} strokeWidth={1.7} />
        <Circle cx="12" cy="12" fill={color} r="1.2" />
      </>
    );
  }
  if (name === 'pencil') {
    return <Path d="M14.2 5.2 18.8 9.8 9 19.6H4.4V15L14.2 5.2Z" stroke={color} strokeLinejoin="round" strokeWidth={1.7} />;
  }
  if (name === 'image') {
    return <Path d="M5 6.5h14v11H5v-11Zm0 8 3.2-3.2 2.4 2.4 2.2-2.2L19 15M9 9.2h.1" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.7} />;
  }
  if (name === 'chevron') {
    return <Path d="m9 6 6 6-6 6" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />;
  }
  if (name === 'community') {
    return (
      <>
        <Circle cx="9" cy="8.2" r="2.5" stroke={color} strokeWidth={1.7} />
        <Circle cx="16.4" cy="9" r="2" stroke={color} strokeWidth={1.7} />
        <Path d="M3.8 18.6v-.4a3.8 3.8 0 0 1 3.8-3.8h2.8a3.8 3.8 0 0 1 3.8 3.8v.4" stroke={color} strokeLinecap="round" strokeWidth={1.7} />
        <Path d="M14.4 14.6a3.2 3.2 0 0 1 3.2 3.1v.9" stroke={color} strokeLinecap="round" strokeWidth={1.7} />
      </>
    );
  }
  return (
    <>
      <Circle cx="12" cy="6" fill={color} r="1.5" />
      <Circle cx="12" cy="12" fill={color} r="1.5" />
      <Circle cx="12" cy="18" fill={color} r="1.5" />
    </>
  );
}
