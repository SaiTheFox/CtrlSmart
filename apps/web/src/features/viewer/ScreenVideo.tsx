import { type RefObject, useEffect, useState } from "react";
import type { VideoSize } from "./session-state";
import styles from "./ViewerPage.module.css";

type ScreenVideoProps = {
  stream: MediaStream;
  /** Null scales the screen to fit the window; a size shows it pixel for pixel. */
  actualSize: VideoSize | null;
  /** The video element, for remote input to read positions from and listen on. */
  videoRef: RefObject<HTMLVideoElement | null>;
  /** True while the technician controls the endpoint: the video takes keyboard focus. */
  controlling: boolean;
};

/**
 * The remote screen. Muted and inline so browsers start it without a click. Until the first
 * image arrives (the agent may be waking a sleeping display) it says so instead of showing black.
 */
export function ScreenVideo({ stream, actualSize, videoRef, controlling }: ScreenVideoProps) {
  const [hasImage, setHasImage] = useState(false);
  useEffect(() => {
    setHasImage(false);
    if (videoRef.current !== null) {
      videoRef.current.srcObject = stream;
    }
  }, [stream, videoRef]);
  // One video pixel per screen pixel, whatever the browser's zoom or display scaling.
  const style =
    actualSize === null ? undefined : { width: `${actualSize.width / window.devicePixelRatio}px` };
  return (
    <>
      <video
        ref={videoRef}
        className={`${actualSize === null ? styles.fit : styles.actual} ${controlling ? styles.controlling : ""}`}
        style={style}
        tabIndex={controlling ? 0 : -1}
        aria-label={
          controlling ? "Remote screen: click to control, type to send keys" : "Remote screen"
        }
        autoPlay
        muted
        playsInline
        onLoadedData={() => setHasImage(true)}
      />
      {!hasImage && <p className={styles.waiting}>Waiting for the screen image…</p>}
    </>
  );
}
