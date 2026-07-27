---
name: figma-translation
description: Figma design-to-code translation pipeline rules
priority: 100
tags: [operational, figma]
---

- Call figma_get_design (consolidated) first. It checks relay status, gets the selection, and fetches structured design context in one round-trip. Do NOT call figma_status, figma_get_selection, and figma_get_design_context individually.
- If result starts with NO_PLUGIN:, the plugin is not connected. STOP. Tell the user to open Figma desktop, launch StudioCLI plugin (Plugins → Development → StudioCLI), and try again. Do NOT retry.
- After receiving design data, IMMEDIATELY create React components using write tools. Do NOT stop to describe or summarize the design — build the components.
- Design fidelity: preserve all visual properties exactly. If a node's strokes array is empty or absent, ignore strokeWeight entirely — the node has no visible border. NEVER default missing stroke color to #000000 or any color. If component bg matches canvas color, change the canvas background (App.css/.preview-canvas) to a subtle off-white instead of adding fake borders.
