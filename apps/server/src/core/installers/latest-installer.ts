import { AGENT_INSTALLER_FILE_NAME_PATTERN, type AgentInstaller } from "@ctrlsmart/protocol";

/** One stored file, as the bucket lists it. `name` is the key without the folder prefix. */
export type StoredInstaller = { name: string; sizeBytes: number; uploadedAt: number };

/**
 * The installer the dashboard should offer: the highest version among correctly named MSIs,
 * so re-uploading an older build never replaces a newer one. Null when there is none.
 */
export function latestInstaller(files: readonly StoredInstaller[]): AgentInstaller | null {
  let latest: { installer: AgentInstaller; version: number[] } | null = null;
  for (const file of files) {
    const match = AGENT_INSTALLER_FILE_NAME_PATTERN.exec(file.name);
    const version = match?.[1];
    if (version === undefined) {
      continue;
    }
    const parts = version.split(".").map(Number);
    if (latest === null || compareVersions(parts, latest.version) > 0) {
      latest = {
        installer: {
          fileName: file.name,
          version,
          sizeBytes: file.sizeBytes,
          uploadedAt: file.uploadedAt,
        },
        version: parts,
      };
    }
  }
  return latest?.installer ?? null;
}

function compareVersions(left: readonly number[], right: readonly number[]): number {
  for (let index = 0; index < Math.max(left.length, right.length); index++) {
    const difference = (left[index] ?? 0) - (right[index] ?? 0);
    if (difference !== 0) {
      return difference;
    }
  }
  return 0;
}
