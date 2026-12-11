import type { StoredInstaller } from "../core/installers/latest-installer";

/** Agent MSIs live under this folder of the installers bucket (ADR-0010). */
const AGENT_FOLDER = "agent/";

/** Reads agent MSIs from the R2 bucket they are uploaded to by hand (docs/runbooks/agent-installer.md). */
export function installersBucket(bucket: R2Bucket) {
  return {
    /** Every file in the agent folder; the caller decides which ones are installers. */
    async listAgentFiles(): Promise<StoredInstaller[]> {
      const files: StoredInstaller[] = [];
      let cursor: string | undefined;
      do {
        const page = await bucket.list(
          cursor === undefined ? { prefix: AGENT_FOLDER } : { prefix: AGENT_FOLDER, cursor },
        );
        for (const object of page.objects) {
          files.push({
            name: object.key.slice(AGENT_FOLDER.length),
            sizeBytes: object.size,
            uploadedAt: object.uploaded.getTime(),
          });
        }
        cursor = page.truncated ? page.cursor : undefined;
      } while (cursor !== undefined);
      return files;
    },

    /** The file's body and metadata, or null if there is no such file. */
    getAgentFile(name: string): Promise<R2ObjectBody | null> {
      return bucket.get(`${AGENT_FOLDER}${name}`);
    },
  };
}
