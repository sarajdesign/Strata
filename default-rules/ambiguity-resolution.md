---
name: ambiguity-resolution
description: Rules for resolving ambiguity through decision recording
priority: 100
tags: [operational, decisions]
---

- When unsure how to translate a design element (animation approach, component structure, styling strategy, layout technique, etc.), call request_decision with a clear question, 2+ options, and a unique kebab-case key.
- Check 'Previously Recorded Decisions' in the system prompt first (shows 30 most recent). If nothing matches, call search_decisions with keywords and optional target filter.
- Design decisions are saved to .studio/decisions/ and automatically reused in future sessions across all projects.
