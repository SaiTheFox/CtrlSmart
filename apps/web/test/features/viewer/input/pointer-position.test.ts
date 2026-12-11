import { describe, expect, it } from "vitest";
import { pointerPosition } from "../../../../src/features/viewer/input/pointer-position";

const VIDEO = { width: 1920, height: 1080 };

describe("pointerPosition", () => {
  it("maps a video that fills its element directly", () => {
    const element = { left: 100, top: 50, width: 960, height: 540 };

    expect(pointerPosition(100 + 480, 50 + 135, element, VIDEO)).toEqual({
      position: { x: 0.5, y: 0.25 },
      onImage: true,
    });
  });

  it("skips the bars that object-fit: contain adds", () => {
    // A 16:9 image in a square element: 1000 wide, 562.5 tall, bars of 218.75 above and below.
    const element = { left: 0, top: 0, width: 1000, height: 1000 };

    const topLeft = pointerPosition(0, 218.75, element, VIDEO)?.position;
    const bottomRight = pointerPosition(1000, 781.25, element, VIDEO)?.position;

    expect(topLeft?.x).toBeCloseTo(0);
    expect(topLeft?.y).toBeCloseTo(0);
    expect(bottomRight?.x).toBeCloseTo(1);
    expect(bottomRight?.y).toBeCloseTo(1);
  });

  it("clamps a point over the bars to the image edge and says it is off the image", () => {
    const element = { left: 0, top: 0, width: 1000, height: 1000 };

    expect(pointerPosition(500, 10, element, VIDEO)).toEqual({
      position: { x: 0.5, y: 0 },
      onImage: false,
    });
  });

  it("returns null until the video has a size", () => {
    expect(
      pointerPosition(1, 1, { left: 0, top: 0, width: 10, height: 10 }, { width: 0, height: 0 }),
    ).toBeNull();
  });
});
