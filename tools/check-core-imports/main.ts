/**
 * CLI: fails (exit code 1) if apps/server/src/core or apps/server/src/lib imports
 * anything the layering rules forbid. Run with `pnpm check-core-imports`.
 */
import { existsSync, readdirSync, readFileSync } from "node:fs";
import path from "node:path";
import { findViolations, type SourceFile } from "./find-violations.ts";

const REPO_ROOT = path.resolve(import.meta.dirname, "../..");
const CHECKED_DIRS = ["apps/server/src/core", "apps/server/src/lib"];
const SOURCE_FILE_PATTERN = /\.tsx?$/;

function readSourceFiles(repoRelativeDir: string): SourceFile[] {
  const absoluteDir = path.join(REPO_ROOT, repoRelativeDir);
  if (!existsSync(absoluteDir)) {
    console.log(
      `check-core-imports: ${repoRelativeDir} does not exist yet; nothing to check there.`,
    );
    return [];
  }
  return readdirSync(absoluteDir, { recursive: true, encoding: "utf8" })
    .filter((entry) => SOURCE_FILE_PATTERN.test(entry))
    .map((entry) => ({
      path: path.posix.join(repoRelativeDir, entry.split(path.sep).join("/")),
      source: readFileSync(path.join(absoluteDir, entry), "utf8"),
    }));
}

const files = CHECKED_DIRS.flatMap(readSourceFiles);
const violations = findViolations(files);

for (const violation of violations) {
  console.error(`${violation.file}: imports "${violation.specifier}" (${violation.reason})`);
}

if (violations.length > 0) {
  console.error(`check-core-imports: ${violations.length} forbidden import(s).`);
  process.exitCode = 1;
} else {
  console.log(`check-core-imports: ${files.length} file(s) checked, no forbidden imports.`);
}
