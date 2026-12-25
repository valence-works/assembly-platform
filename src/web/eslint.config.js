import js from "@eslint/js";
import reactHooks from "eslint-plugin-react-hooks";
import sonarjs from "eslint-plugin-sonarjs";
import { defineConfig, globalIgnores } from "eslint/config";
import tseslint from "typescript-eslint";

// Size limits for TypeScript. The same numbers apply to C# in SonarLint.xml.
const sizeLimits = {
  "max-lines": ["error", 300],
  "max-lines-per-function": ["error", 40],
  "max-params": ["error", 5],
  "sonarjs/cognitive-complexity": ["error", 15],
};

export default defineConfig(globalIgnores(["src/api/schema.d.ts"]), {
  files: ["**/*.{ts,tsx,js}"],
  extends: [js.configs.recommended, tseslint.configs.strict, reactHooks.configs.flat.recommended],
  plugins: { sonarjs },
  rules: sizeLimits,
});
