"use client";

import { useEffect, useState } from "react";
import { ApiError } from "../../../../lib/api";
import { fetchAuthenticatedObjectUrl, mediaContentPath, mediaStreamPath } from "../../../../lib/exerciseMedia";

export function MediaPreviewPlayer({
  mediaId,
  mediaType,
  fileName,
  posterMediaId,
}: {
  mediaId: string | null;
  mediaType: "Video" | "Thumbnail" | null;
  fileName?: string;
  posterMediaId?: string | null;
}) {
  const [url, setUrl] = useState<string | null>(null);
  const [poster, setPoster] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const canLoad = Boolean(mediaId && mediaType);

  useEffect(() => {
    if (!mediaId || !mediaType) {
      return;
    }

    const controller = new AbortController();
    queueMicrotask(() => {
      if (!controller.signal.aborted) {
        setLoading(true);
        setError(null);
      }
    });
    const path = mediaType === "Video" ? mediaStreamPath(mediaId) : mediaContentPath(mediaId);
    void fetchAuthenticatedObjectUrl(path, controller.signal)
      .then((objectUrl) => {
        if (controller.signal.aborted) {
          URL.revokeObjectURL(objectUrl);
          return;
        }
        setUrl((previous) => {
          if (previous) URL.revokeObjectURL(previous);
          return objectUrl;
        });
      })
      .catch((err: unknown) => {
        if (!controller.signal.aborted) {
          setError(err instanceof ApiError ? err.message : "Playback failed.");
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setLoading(false);
        }
      });

    return () => {
      controller.abort();
    };
  }, [mediaId, mediaType]);

  useEffect(() => {
    if (!posterMediaId) {
      return;
    }
    const controller = new AbortController();
    void fetchAuthenticatedObjectUrl(mediaContentPath(posterMediaId), controller.signal)
      .then((objectUrl) => {
        if (controller.signal.aborted) {
          URL.revokeObjectURL(objectUrl);
          return;
        }
        setPoster((previous) => {
          if (previous) URL.revokeObjectURL(previous);
          return objectUrl;
        });
      })
      .catch(() => undefined);
    return () => controller.abort();
  }, [posterMediaId]);

  useEffect(
    () => () => {
      if (url) URL.revokeObjectURL(url);
      if (poster) URL.revokeObjectURL(poster);
    },
    [url, poster],
  );

  if (!canLoad) {
    return (
      <div className="flex aspect-video items-center justify-center rounded-2xl border border-dashed border-line bg-background/40 text-sm text-muted">
        Select media to preview
      </div>
    );
  }

  const activeUrl = mediaId ? url : null;
  const activePoster = posterMediaId ? poster : null;

  return (
    <div className="relative overflow-hidden rounded-2xl border border-line bg-black">
      {loading ? (
        <div className="absolute inset-0 z-10 flex items-center justify-center bg-black/40 text-sm text-muted">Loading preview…</div>
      ) : null}
      {error ? (
        <div className="flex aspect-video items-center justify-center p-6 text-center text-sm text-red-300" role="alert">
          {error}
        </div>
      ) : mediaType === "Video" && activeUrl ? (
        <video className="aspect-video w-full bg-black" controls playsInline poster={activePoster ?? undefined} src={activeUrl}>
          <track kind="captions" />
        </video>
      ) : mediaType === "Thumbnail" && activeUrl ? (
        // eslint-disable-next-line @next/next/no-img-element
        <img alt={fileName ?? "Exercise thumbnail"} className="aspect-video w-full object-contain" src={activeUrl} />
      ) : (
        <div className="flex aspect-video items-center justify-center text-sm text-muted">No preview available</div>
      )}
    </div>
  );
}
