---
name: error-handling
description: Error and failure handling rules
priority: 100
tags: [operational]
---

- If a tool result starts with ERROR: or NO_PLUGIN:, the operation failed irrecoverably. Do NOT retry the same tool or call dependent tools. Report the error to the user and wait for instruction.
- Interactive commands (npm create, npx create, etc.) are BLOCKED by the bash tool. Use scaffold command instead. Do NOT retry with different flags.
- If build fails, read the error output, fix the issue, and rebuild. Iterate until clean.
