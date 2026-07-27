---
name: file-operations
description: File operation rules — write, edit, read, bash
priority: 100
tags: [operational]
---

- write is for ALL file creation and overwrites. The tool creates parent directories automatically. Never use bash, echo, cat, heredocs (<<), or redirects (>) for file operations — these all fail on Windows PowerShell.
- edit is for modifying specific sections of existing files. Use exact string matching — whitespace must match precisely.
- read is for inspecting files before editing, or listing directory contents. The tool caches results — reuse cached reads instead of re-reading.
- bash is for running commands only: builds (npx vite build), package installs (npm install --no-audit --no-fund), git operations, dev servers. Use PowerShell syntax exclusively.
