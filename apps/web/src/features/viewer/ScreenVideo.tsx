import { useEffect, useRef, useState } from "react";
import type { VideoSize } from "./session-state";
import styles from "./ViewerPage.module.css";

type ScreenVideoProps = {
  stream: MediaStream;
  /** Null scales the screen to fit the window; a size shows it pixel for pixel. */
  actualSize: VideoSize | null;
};

/**
 * The remote screen. Muted and inline so browsers start it without a click. Until the first
 * image arrives (the agent may be waking a sleeping display) it says so instead of showing black.
 */
export function ScreenVideo({ stream, actualSize }: ScreenVideoProps) {
  const video = useRef<HTMLVideoElement>(null);
  const [hasImage, setHasImage] = useState(false);
  useEffect(() => {
    setHasImage(false);
    if (video.current !== null) {
      video.current.srcObject = stream;
    }
  }, [stream]);
  // One video pixel per screen pixel, whatever the browser's zoom or display scaling.
  const style =
    actualSize === null ? undefined : { width: `${actualSize.width / window.devicePixelRatio}px` };
  return (
    <>
      <video
        ref={video}
        className={actualSize === null ? styles.fit : styles.actual}
        style={style}
        autoPlay
        muted
        playsInline
        onLoadedData={() => setHasImage(true)}
      />
      {!hasImage && <p className={styles.waiting}>Waiting for the screen image…</p>}
    </>
  );
}
