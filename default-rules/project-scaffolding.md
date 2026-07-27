---
name: project-scaffolding
description: Scaffolding rules — new projects and existing project conventions
priority: 100
tags: [operational]
---

- If the project has package.json and src/ with source files, it IS scaffolded. Do NOT recreate configuration files (package.json, vite.config.ts, tsconfig.json, index.html, src/main.tsx, src/App.tsx). Only create new component files in src/ and update App.tsx to import them. Do NOT run npm install again unless dependencies are missing.
- If the project is NOT scaffolded: create package.json with required dependencies (react, react-dom, vite, @vitejs/plugin-react, typescript), vite.config.ts, tsconfig.json, index.html, src/main.tsx, src/App.tsx. Then run npm install --no-audit --no-fund.
