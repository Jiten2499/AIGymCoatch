import { apiClient } from '../../../services/api/client';
import type { CommunityCommentPage, CommunityFeedPage, CommunityFollowing, CommunityMember, CommunityNotificationPage, CommunityPost, CommunityProfile, CommunityReport, CommunityShareOptions, CreatePostInput } from '../types';

export async function getCommunityFeed(type: string, cursor?: string, signal?: AbortSignal): Promise<CommunityFeedPage> {
  const response = await apiClient.get<CommunityFeedPage>('/community/feed', { params: { type, cursor, take: 20 }, signal });
  return response.data;
}

export async function getCommunityPost(id: string, signal?: AbortSignal): Promise<CommunityPost> {
  const response = await apiClient.get<CommunityPost>(`/community/posts/${id}`, { signal });
  return response.data;
}

export async function createCommunityPost(input: CreatePostInput): Promise<CommunityPost> {
  const response = await apiClient.post<CommunityPost>('/community/posts', input);
  return response.data;
}

export async function updateCommunityPost(id: string, caption: string): Promise<CommunityPost> {
  const response = await apiClient.put<CommunityPost>(`/community/posts/${id}`, { caption });
  return response.data;
}

export async function deleteCommunityPost(id: string): Promise<void> {
  await apiClient.delete(`/community/posts/${id}`);
}

export async function attachCommunityMedia(id: string, uri: string, fileName: string, contentType: string, onProgress?: (ratio: number) => void): Promise<CommunityPost> {
  const body = new FormData();
  body.append('file', { uri, name: fileName, type: contentType } as unknown as Blob);
  const response = await apiClient.post<CommunityPost>(`/community/posts/${id}/media`, body, {
    headers: { 'Content-Type': 'multipart/form-data' },
    onUploadProgress: (event) => {
      if (onProgress && event.total) {
        onProgress(event.loaded / event.total);
      }
    },
  });
  return response.data;
}

export async function toggleCommunityLike(id: string): Promise<CommunityPost> {
  const response = await apiClient.post<CommunityPost>(`/community/posts/${id}/like`);
  return response.data;
}

export async function listCommunityComments(id: string, cursor?: string, signal?: AbortSignal): Promise<CommunityCommentPage> {
  const response = await apiClient.get<CommunityCommentPage>(`/community/posts/${id}/comments`, { params: { cursor, take: 20 }, signal });
  return response.data;
}

export async function addCommunityComment(id: string, content: string): Promise<{ id: string }> {
  const response = await apiClient.post<{ id: string }>(`/community/posts/${id}/comments`, { content });
  return response.data;
}

export async function deleteCommunityComment(id: string): Promise<void> {
  await apiClient.delete(`/community/comments/${id}`);
}

export async function getCommunityProfile(id: string, signal?: AbortSignal): Promise<CommunityProfile> {
  const response = await apiClient.get<CommunityProfile>(`/community/members/${id}`, { signal });
  return response.data;
}

export async function listMemberPosts(id: string, achievements: boolean, signal?: AbortSignal): Promise<CommunityFeedPage> {
  const response = await apiClient.get<CommunityFeedPage>(`/community/members/${id}/posts`, { params: { achievements, take: 20 }, signal });
  return response.data;
}

export async function searchCommunityMembers(term: string, signal?: AbortSignal): Promise<CommunityMember[]> {
  const response = await apiClient.get<CommunityMember[]>('/community/members', { params: { term: term || undefined }, signal });
  return response.data;
}

export async function listCommunityFollowing(take = 20, signal?: AbortSignal): Promise<CommunityFollowing> {
  const response = await apiClient.get<CommunityFollowing>('/community/following', { params: { take }, signal });
  return response.data;
}

export async function followMember(id: string): Promise<CommunityProfile> {
  const response = await apiClient.post<CommunityProfile>(`/community/members/${id}/follow`);
  return response.data;
}

export async function unfollowMember(id: string): Promise<CommunityProfile> {
  const response = await apiClient.delete<CommunityProfile>(`/community/members/${id}/follow`);
  return response.data;
}

export async function setCommunityBlock(id: string, kind: 'Mute' | 'Block', enabled: boolean): Promise<void> {
  await apiClient.put(`/community/members/${id}/block`, { kind, enabled });
}

export async function getShareOptions(signal?: AbortSignal): Promise<CommunityShareOptions> {
  const response = await apiClient.get<CommunityShareOptions>('/community/share-options', { signal });
  return response.data;
}

export async function listCommunityNotifications(cursor?: string, signal?: AbortSignal): Promise<CommunityNotificationPage> {
  const response = await apiClient.get<CommunityNotificationPage>('/community/notifications', { params: { cursor, take: 20 }, signal });
  return response.data;
}

export async function markCommunityNotificationsRead(): Promise<void> {
  await apiClient.post('/community/notifications/read-all');
}

export async function reportCommunity(targetType: 'Post' | 'Comment', targetId: string, reason: string, description?: string): Promise<CommunityReport> {
  const response = await apiClient.post<CommunityReport>('/community/reports', { targetType, targetId, reason, description });
  return response.data;
}

export async function listCommunityReports(signal?: AbortSignal): Promise<CommunityReport[]> {
  const response = await apiClient.get<CommunityReport[]>('/community/reports', { signal });
  return response.data;
}

export async function resolveCommunityReport(id: string, action: string): Promise<void> {
  await apiClient.post(`/community/reports/${id}/resolve`, { action });
}
