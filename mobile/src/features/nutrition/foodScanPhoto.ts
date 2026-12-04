import * as ImagePicker from 'expo-image-picker';

const maxBytes = 4 * 1024 * 1024;

export type PickedFoodPhoto = { uri: string; mimeType: string; fileName: string };
export type FoodPhotoIssue = { error: 'permission' | 'type' | 'size' };

export async function pickFoodPhoto(source: 'camera' | 'library'): Promise<PickedFoodPhoto | FoodPhotoIssue | null> {
  const permission = source === 'camera'
    ? await ImagePicker.requestCameraPermissionsAsync()
    : await ImagePicker.requestMediaLibraryPermissionsAsync();
  if (!permission.granted) {
    return { error: 'permission' };
  }

  const result = source === 'camera'
    ? await ImagePicker.launchCameraAsync({
      mediaTypes: ['images'],
      allowsEditing: true,
      aspect: [4, 3],
      quality: 0.65,
      exif: false,
    })
    : await ImagePicker.launchImageLibraryAsync({
      mediaTypes: ['images'],
      allowsEditing: true,
      aspect: [4, 3],
      quality: 0.65,
      exif: false,
    });

  if (result.canceled || result.assets.length === 0) {
    return null;
  }

  const asset = result.assets[0];
  const mimeType = asset.mimeType ?? 'image/jpeg';
  if (!['image/jpeg', 'image/png', 'image/webp'].includes(mimeType)) {
    return { error: 'type' };
  }
  if ((asset.fileSize ?? 0) > maxBytes) {
    return { error: 'size' };
  }

  return {
    uri: asset.uri,
    mimeType,
    fileName: asset.fileName ?? (mimeType === 'image/png' ? 'food.png' : 'food.jpg'),
  };
}
