const BYTES_PER_KIB = 1024;
const BYTES_PER_MIB = 1024 * BYTES_PER_KIB;

/** "58.3 MiB", "12 KiB" or "512 B", for showing a download's size. */
export function formatFileSize(bytes: number): string {
  if (bytes >= BYTES_PER_MIB) {
    return `${(bytes / BYTES_PER_MIB).toFixed(1)} MiB`;
  }
  if (bytes >= BYTES_PER_KIB) {
    return `${Math.round(bytes / BYTES_PER_KIB)} KiB`;
  }
  return `${bytes} B`;
}
