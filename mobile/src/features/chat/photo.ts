export function chatPersonPhotoPath(userId: string, hasPhoto?: boolean): string | null {
  if (!hasPhoto || !userId) {
    return null;
  }
  return `/chat/people/${userId}/photo`;
}
