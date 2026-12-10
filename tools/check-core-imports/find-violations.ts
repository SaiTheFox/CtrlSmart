import path from "node:path";

/** A source file to check. `path` is repo-relative with forward slashes. */
export type SourceFile = { path: string; source: string };

export type Violation = { file: string; specifier: string; reason: string };

const SERVER_SRC = "apps/server/src";
const CORE_DIR = `${SERVER_SRC}/core/`;
const LIB_DIR = `${SERVER_SRC}/lib/`;

/**
 * Packages `core/` may use. Everything else is refused, so a new dependency in
 * core is a deliberate edit here (brief §5 layering rules).
 */
const CORE_ALLOWED_PACKAGES: ReadonlySet<string> = new Set(["@ctrlsmart/protocol", "zod"]);

/** Matches `from "x"` (import and re-export), bare `import "x"`, and `import("x")`. */
const IMPORT_PATTERNS = [
  /\bfrom\s*["']([^"']+)["']/g,
  /\bimport\s*["']([^"']+)["']/g,
  /\bimport\s*\(\s*["']([^"']+)["']/g,
];

/**
 * Finds imports that break the server's portable-seam rules:
 * - `core/` may import only `core/`, `lib/`, and the packages in `CORE_ALLOWED_PACKAGES`.
 * - `lib/` may import only `lib/` and packages that are not Cloudflare-specific.
 * Files outside those two folders are not checked.
 */
export function findViolations(files: readonly SourceFile[]): Violation[] {
  return files.flatMap((file) =>
    importSpecifiers(file.source).flatMap((specifier) => {
      const reason = checkImport(file.path, specifier);
      return reason === undefined ? [] : [{ file: file.path, specifier, reason }];
    }),
  );
}

function importSpecifiers(source: string): string[] {
  return IMPORT_PATTERNS.flatMap((pattern) =>
    [...source.matchAll(pattern)].map((match) => match[1] ?? ""),
  );
}

function checkImport(filePath: string, specifier: string): string | undefined {
  if (filePath.startsWith(CORE_DIR)) {
    return checkCoreImport(filePath, specifier);
  }
  if (filePath.startsWith(LIB_DIR)) {
    return checkLibImport(filePath, specifier);
  }
  return undefined;
}

function checkCoreImport(filePath: string, specifier: string): string | undefined {
  if (isRelative(specifier)) {
    const target = resolveRelative(filePath, specifier);
    return isInside(target, CORE_DIR) || isInside(target, LIB_DIR)
      ? undefined
      : `core may import only from core/ and lib/, not ${target}`;
  }
  return CORE_ALLOWED_PACKAGES.has(packageName(specifier))
    ? undefined
    : `core may import only these packages: ${[...CORE_ALLOWED_PACKAGES].join(", ")}`;
}

function checkLibImport(filePath: string, specifier: string): string | undefined {
  if (isRelative(specifier)) {
    const target = resolveRelative(filePath, specifier);
    return isInside(target, LIB_DIR) ? undefined : `lib may import only from lib/, not ${target}`;
  }
  return specifier.startsWith("cloudflare:") || specifier.startsWith("@cloudflare/")
    ? "lib must not depend on Cloudflare-specific modules"
    : undefined;
}

function isRelative(specifier: string): boolean {
  return specifier.startsWith("./") || specifier.startsWith("../");
}

function resolveRelative(filePath: string, specifier: string): string {
  return path.posix.normalize(path.posix.join(path.posix.dirname(filePath), specifier));
}

/** True when `target` is `dir` itself or anything below it (`dir` ends with "/"). */
function isInside(target: string, dir: string): boolean {
  return `${target}/`.startsWith(dir);
}

/** `@scope/name/sub` → `@scope/name`; `name/sub` → `name`. */
function packageName(specifier: string): string {
  const parts = specifier.split("/");
  return specifier.startsWith("@") ? parts.slice(0, 2).join("/") : (parts[0] ?? specifier);
}
