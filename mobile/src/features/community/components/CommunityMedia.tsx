import { useQuery } from '@tanstack/react-query';
import { Image, View, type ImageStyle, type StyleProp, type ViewStyle } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { imageDataUri } from '../../../services/api/image';

export function CommunityMedia({ path, style }: { path: string; style?: StyleProp<ViewStyle> }) {
  const theme = useTheme();
  const photo = useQuery({
    queryKey: ['auth-image', path],
    queryFn: ({ signal }) => imageDataUri(path, signal),
    staleTime: 5 * 60 * 1000,
  });
  if (!photo.data) {
    return photo.isLoading ? <View style={[{ backgroundColor: theme.colors.surfaceMuted }, style]} /> : null;
  }
  return <Image accessibilityIgnoresInvertColors resizeMode="cover" source={{ uri: photo.data }} style={style as StyleProp<ImageStyle>} />;
}
