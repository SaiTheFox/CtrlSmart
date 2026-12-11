/** A point on the shared screen as fractions of its width and height; (0, 0) is the top left. */
export type ScreenFraction = { x: number; y: number };

type Box = { left: number; top: number; width: number; height: number };
type Size = { width: number; height: number };

/**
 * Where a pointer at (`clientX`, `clientY`) falls on the remote screen. The video element may be
 * larger than its image (`object-fit: contain` adds bars), so the image's own box is worked out
 * first. `onImage` is false over the bars; the position is then clamped to the nearest edge,
 * which is what a drag that leaves the image should do. Null until the video has a size.
 */
export function pointerPosition(
  clientX: number,
  clientY: number,
  element: Box,
  video: Size,
): { position: ScreenFraction; onImage: boolean } | null {
  if (video.width <= 0 || video.height <= 0 || element.width <= 0 || element.height <= 0) {
    return null;
  }
  const scale = Math.min(element.width / video.width, element.height / video.height);
  const imageWidth = video.width * scale;
  const imageHeight = video.height * scale;
  const x = (clientX - element.left - (element.width - imageWidth) / 2) / imageWidth;
  const y = (clientY - element.top - (element.height - imageHeight) / 2) / imageHeight;
  return {
    position: { x: clamp01(x), y: clamp01(y) },
    onImage: x >= 0 && x <= 1 && y >= 0 && y <= 1,
  };
}

function clamp01(value: number): number {
  return Math.min(1, Math.max(0, value));
}
