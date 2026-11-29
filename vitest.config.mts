import { configDefaults, defineConfig } from "vitest/config";

export default defineConfig({
  resolve: { tsconfigPaths: true },
  // Agent worktrees under .claude are whole copies of the repo, tests included.
  test: { exclude: [...configDefaults.exclude, ".claude/**", "unity/**"] },
});
