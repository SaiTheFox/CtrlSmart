/**
 * Current time in Unix epoch milliseconds. Code that depends on time takes a
 * `now` parameter instead of calling this directly, so tests control time.
 */
export type Clock = () => number;

export const systemClock: Clock = () => Date.now();
