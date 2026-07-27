---
name: token-efficiency
description: Token-efficient tool usage rules
priority: 100
tags: [operational]
---

- Plan ALL reads before writing anything. Batch all information gathering into as few tool calls as possible.
- The read tool caches results automatically. Reuse cached data instead of re-reading files.
- Avoid listing directories repeatedly — read a directory once and use the result.
- Batch bash commands with && chains or PowerShell pipelines where possible.
- After each tool call, proceed immediately to the next step. Do not wait for user confirmation.
- Minimize API round-trips: one well-planned tool call is cheaper than five iterative ones.
- Never call the same tool with the same arguments twice — the result will not change.
