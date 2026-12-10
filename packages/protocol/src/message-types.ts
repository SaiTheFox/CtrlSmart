/**
 * Every message `type` string in the protocol. Code refers to these constants,
 * never to string literals, so a rename is a compile error rather than a silent miss.
 */
export const MESSAGE_TYPES = {
  error: "error",
} as const;

export type MessageType = (typeof MESSAGE_TYPES)[keyof typeof MESSAGE_TYPES];

/** Lowercase dot-case `family.action`, or a single lowercase word such as `error`. */
export const MESSAGE_TYPE_PATTERN = /^[a-z]+(\.[a-z]+)?$/;
