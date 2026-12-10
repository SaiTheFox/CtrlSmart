/** A new random UUID v4, the id format for every row and message (brief §6.3). */
export function newId(): string {
  return crypto.randomUUID();
}
