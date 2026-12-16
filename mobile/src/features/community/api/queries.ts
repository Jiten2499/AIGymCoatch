import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { addCommunityComment, attachCommunityMedia, createCommunityPost, deleteCommunityComment, deleteCommunityPost, followMember, getCommunityFeed, getCommunityPost, getCommunityProfile, getShareOptions, listCommunityComments, listCommunityFollowing, listCommunityNotifications, listCommunityReports, listMemberPosts, markCommunityNotificationsRead, reportCommunity, resolveCommunityReport, searchCommunityMembers, setCommunityBlock, toggleCommunityLike, unfollowMember, updateCommunityPost } from './community.api';
import type { CommunityFeedPage, CommunityPost, CreatePostInput } from '../types';

export const communityFeedKey = (type: string) => ['community', 'feed', type] as const;

export function useCommunityFeed(type: string, enabled = true) {
  return useInfiniteQuery({
    queryKey: communityFeedKey(type),
    initialPageParam: undefined as string | undefined,
    queryFn: ({ pageParam, signal }) => getCommunityFeed(type, pageParam, signal),
    getNextPageParam: (page) => page.nextCursor ?? undefined,
    enabled,
  });
}

export function useCommunityPost(id: string) {
  return useQuery({ queryKey: ['community', 'post', id], queryFn: ({ signal }) => getCommunityPost(id, signal) });
}

export function useCommunityComments(id: string) {
  return useInfiniteQuery({
    queryKey: ['community', 'comments', id],
    initialPageParam: undefined as string | undefined,
    queryFn: ({ pageParam, signal }) => listCommunityComments(id, pageParam, signal),
    getNextPageParam: (page) => page.nextCursor ?? undefined,
  });
}

export function useCommunityProfile(id: string) {
  return useQuery({ queryKey: ['community', 'profile', id], queryFn: ({ signal }) => getCommunityProfile(id, signal) });
}

export function useMemberPosts(id: string, achievements: boolean) {
  return useQuery({ queryKey: ['community', 'member-posts', id, achievements], queryFn: ({ signal }) => listMemberPosts(id, achievements, signal) });
}

export function useCommunityMembers(term: string, enabled = true) {
  return useQuery({ queryKey: ['community', 'members', term], queryFn: ({ signal }) => searchCommunityMembers(term, signal), enabled });
}

export function useCommunityFollowing(enabled: boolean, take = 20) {
  return useQuery({ queryKey: ['community', 'following', take], queryFn: ({ signal }) => listCommunityFollowing(take, signal), enabled });
}

export function useShareOptions() {
  return useQuery({ queryKey: ['community', 'share-options'], queryFn: ({ signal }) => getShareOptions(signal) });
}

export function useCommunityNotifications() {
  return useInfiniteQuery({
    queryKey: ['community', 'notifications'],
    initialPageParam: undefined as string | undefined,
    queryFn: ({ pageParam, signal }) => listCommunityNotifications(pageParam, signal),
    getNextPageParam: (page) => page.nextCursor ?? undefined,
  });
}

export function useCommunityReports() {
  return useQuery({ queryKey: ['community', 'reports'], queryFn: ({ signal }) => listCommunityReports(signal) });
}

function replacePost(pages: CommunityFeedPage[] | undefined, next: CommunityPost) {
  return pages?.map((page) => ({ ...page, items: page.items.map((item) => item.id === next.id ? next : item) }));
}

export function useToggleLike() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => toggleCommunityLike(id),
    onMutate: async (id) => {
      await client.cancelQueries({ queryKey: ['community'] });
      const previous = client.getQueriesData<{ pages: CommunityFeedPage[] }>({ queryKey: ['community', 'feed'] });
      const memberPosts = client.getQueriesData<CommunityFeedPage>({ queryKey: ['community', 'member-posts'] });
      const flip = (item: CommunityPost) => item.id === id ? { ...item, likedByMe: !item.likedByMe, likeCount: item.likeCount + (item.likedByMe ? -1 : 1) } : item;
      client.setQueriesData<{ pages: CommunityFeedPage[] }>({ queryKey: ['community', 'feed'] }, (current) => current ? {
        ...current,
        pages: current.pages.map((page) => ({ ...page, items: page.items.map(flip) })),
      } : current);
      client.setQueriesData<CommunityFeedPage>({ queryKey: ['community', 'member-posts'] }, (current) => current?.items ? { ...current, items: current.items.map(flip) } : current);
      return { previous, memberPosts };
    },
    onError: (_error, _id, context) => {
      context?.previous.forEach(([key, value]) => client.setQueryData(key, value));
      context?.memberPosts.forEach(([key, value]) => client.setQueryData(key, value));
    },
    onSuccess: (post) => {
      client.setQueryData(['community', 'post', post.id], post);
      client.setQueriesData<{ pages: CommunityFeedPage[] }>({ queryKey: ['community', 'feed'] }, (current) => current ? { ...current, pages: replacePost(current.pages, post) ?? current.pages } : current);
      client.setQueriesData<CommunityFeedPage>({ queryKey: ['community', 'member-posts'] }, (current) => current?.items ? { ...current, items: current.items.map((item) => item.id === post.id ? post : item) } : current);
    },
  });
}

export function useCreatePost() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: async (input: CreatePostInput & { photo?: { uri: string; fileName: string; contentType: string }; onProgress?: (ratio: number) => void }) => {
      const post = await createCommunityPost(input);
      if (!input.photo) {
        return post;
      }
      return attachCommunityMedia(post.id, input.photo.uri, input.photo.fileName, input.photo.contentType, input.onProgress);
    },
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['community'] });
    },
  });
}

export function useUpdatePost() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { id: string; caption: string }) => updateCommunityPost(input.id, input.caption),
    onSuccess: async (post) => {
      client.setQueryData(['community', 'post', post.id], post);
      await client.invalidateQueries({ queryKey: ['community', 'feed'] });
    },
  });
}

export function useDeletePost() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: deleteCommunityPost,
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['community'] });
    },
  });
}

export function useAddComment(postId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (content: string) => addCommunityComment(postId, content),
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['community', 'comments', postId] });
      await client.invalidateQueries({ queryKey: ['community', 'post', postId] });
    },
  });
}

export function useDeleteComment(postId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: deleteCommunityComment,
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['community', 'comments', postId] });
    },
  });
}

export function useFollowMember() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { id: string; follow: boolean }) => input.follow ? followMember(input.id) : unfollowMember(input.id),
    onSuccess: async (profile) => {
      client.setQueryData(['community', 'profile', profile.userId], profile);
      await client.invalidateQueries({ queryKey: ['community', 'feed'] });
    },
  });
}

export function useReportContent() {
  return useMutation({ mutationFn: (input: { targetType: 'Post' | 'Comment'; targetId: string; reason: string; description?: string }) => reportCommunity(input.targetType, input.targetId, input.reason, input.description) });
}

export function useResolveReport() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { id: string; action: string }) => resolveCommunityReport(input.id, input.action),
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['community'] });
    },
  });
}

export function useMarkCommunityRead() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: markCommunityNotificationsRead,
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['community', 'notifications'] });
      await client.invalidateQueries({ queryKey: ['community', 'feed'] });
    },
  });
}

export function useSetBlock() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { id: string; kind: 'Mute' | 'Block'; enabled: boolean }) => setCommunityBlock(input.id, input.kind, input.enabled),
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ['community'] });
    },
  });
}
