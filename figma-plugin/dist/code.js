// StudioCLI Figma Plugin Sandbox v0.1.0
// Runs inside Figma's plugin context. Handles tool calls from the relay.

// --- Bridge Protocol ---
const BRIDGE_TAG = '@studiocli/bridge';

function createToolCall(id, method, params) {
  return { tag: BRIDGE_TAG, kind: 'tool-call', id, method, params };
}
function createToolResult(id, result) {
  return { tag: BRIDGE_TAG, kind: 'tool-result', id, result };
}
function createToolError(id, code, message) {
  return { tag: BRIDGE_TAG, kind: 'tool-error', id, code, message };
}
function createContextEvent(fileName, pageId, pageName, selection) {
  return {
    tag: BRIDGE_TAG, kind: 'context',
    fileName, pageId, pageName,
    selectionCount: selection.length,
    selection: selection.slice(0, 25).map(n => ({
      id: n.id, name: n.name, type: n.type,
      width: n.width, height: n.height
    })),
    editorType: figma.editorType,
    apiVersion: '1.0.0'
  };
}

// --- Emit context on init, page change, selection change ---
function emitContext() {
  const selection = figma.currentPage.selection;
  figma.ui.postMessage(createContextEvent(
    figma.root.name,
    figma.currentPage.id,
    figma.currentPage.name,
    selection
  ));
}

figma.on('currentpagechange', emitContext);
figma.on('selectionchange', emitContext);

// Show UI
figma.showUI(__html__, { width: 292, height: 360, title: 'StudioCLI' });
emitContext();

function simpleHash(str) {
  let h = 0;
  for (let i = 0; i < str.length; i++) {
    h = ((h << 5) - h) + str.charCodeAt(i);
    h |= 0;
  }
  return Math.abs(h).toString(16);
}

function colorToString(c) {
  if (!c) return undefined;
  return '#' + [c.r, c.g, c.b].map(v => Math.round(v * 255).toString(16).padStart(2, '0')).join('');
}

function serializeContextNode(node, detail, maxDepth, depth, dedupe, seenComponents, globalStyles) {
  const base = { id: node.id, name: node.name, type: node.type };
  if (detail === 0) return base;

  base.x = node.x;
  base.y = node.y;
  base.width = node.width;
  base.height = node.height;
  if (node.visible === false) base.visible = false;
  if (detail === 1) return base;

  if (node.locked) base.locked = true;
  if (node.rotation) base.rotation = node.rotation;
  if (node.opacity !== 1) base.opacity = node.opacity;
  if (node.blendMode && node.blendMode !== 'PASS_THROUGH') base.blendMode = node.blendMode;

  if (node.strokeWeight !== figma.mixed && node.strokeWeight !== undefined) base.strokeWeight = node.strokeWeight;
  if (node.strokeAlign) base.strokeAlign = node.strokeAlign;
  if (node.cornerRadius !== undefined && node.cornerRadius !== 0) {
    base.cornerRadius = node.cornerRadius;
    if (node.cornerRadius === figma.mixed) {
      base.cornerRadii = [node.topLeftRadius, node.topRightRadius, node.bottomRightRadius, node.bottomLeftRadius];
    }
  }

  const autoLayout = serializeAutoLayout(node);
  if (autoLayout) base.autoLayout = autoLayout;

  // Paint / effect dedup via hash
  if (node.fills && node.fills.length > 0) {
    const key = hashPaints(node.fills);
    globalStyles[key] = simplifyPaints(node.fills);
    base.fillRef = key;
  }
  if (node.strokes && node.strokes.length > 0) {
    const key = hashPaints(node.strokes);
    globalStyles[key] = simplifyPaints(node.strokes);
    base.strokeRef = key;
  }
  if (node.effects && node.effects.length > 0) {
    const key = hashEffects(node.effects);
    globalStyles[key] = node.effects.map(e => ({ type: e.type, visible: e.visible, radius: e.radius }));
    base.effectRef = key;
  }

  // Text
  if (node.type === 'TEXT') {
    base.characters = node.characters;
    if (node.fontSize !== figma.mixed) base.fontSize = node.fontSize;
    if (node.fontName !== figma.mixed && node.fontName) {
      base.fontName = { family: node.fontName.family, style: node.fontName.style };
    }
    if (node.lineHeight && node.lineHeight.unit !== 'AUTO') {
      base.lineHeight = { unit: node.lineHeight.unit, value: node.lineHeight.value };
    }
    if (node.letterSpacing && node.letterSpacing.value !== 0) {
      base.letterSpacing = { unit: node.letterSpacing.unit, value: node.letterSpacing.value };
    }
    if (node.textCase && node.textCase !== 'ORIGINAL') base.textCase = node.textCase;
    if (node.textDecoration && node.textDecoration !== 'NONE') base.textDecoration = node.textDecoration;
    if (node.textAutoResize) base.textAutoResize = node.textAutoResize;
    if (node.paragraphSpacing) base.paragraphSpacing = node.paragraphSpacing;
    if (node.paragraphIndent) base.paragraphIndent = node.paragraphIndent;
  }

  // Component dedup
  if (dedupe && node.type === 'INSTANCE' && node.mainComponent) {
    const compId = node.mainComponent.id;
    if (seenComponents.has(compId)) {
      base.deduped = true;
    } else {
      seenComponents.add(compId);
    }
    base.mainComponentId = compId;
    if (node.mainComponent.parent && node.mainComponent.parent.type === 'COMPONENT_SET') {
      base.componentSetId = node.mainComponent.parent.id;
    }
  }

  // Children
  if (maxDepth < 0 || depth < maxDepth) {
    if ('children' in node && Array.isArray(node.children) && node.children.length > 0) {
      base.children = node.children.map(c => serializeContextNode(c, detail, maxDepth, depth + 1, dedupe, seenComponents, globalStyles));
    }
  } else if ('children' in node && Array.isArray(node.children) && node.children.length > 0) {
    base.truncated = true;
  }

  return base;
}

function hashPaints(paints) {
  return 'fill_' + simpleHash(JSON.stringify(paints.map(p => ({
    type: p.type, color: p.type === 'SOLID' ? colorToString(p.color) : undefined,
    opacity: p.opacity !== 1 ? p.opacity : undefined,
    visible: p.visible === false ? false : undefined
  })))).slice(0, 8);
}

function hashEffects(effects) {
  return 'effect_' + simpleHash(JSON.stringify(effects.map(e => ({ type: e.type, visible: e.visible, radius: e.radius })))).slice(0, 8);
}

function simplifyPaints(paints) {
  return paints.map(p => {
    const base = { type: p.type };
    if (p.type === 'SOLID' && p.color) base.color = colorToString(p.color);
    if (p.opacity !== 1) base.opacity = p.opacity;
    if (p.visible === false) base.visible = false;
    return base;
  });
}

function countContextNodes(nodes) {
  let count = 0;
  for (const n of nodes) {
    count++;
    if (n.children) count += countContextNodes(n.children);
  }
  return count;
}

function countDeduped(nodes) {
  let count = 0;
  for (const n of nodes) {
    if (n.deduped) count++;
    if (n.children) count += countDeduped(n.children);
  }
  return count;
}

function computeContextMetrics(nodes, globalStyles) {
  return {
    totalNodes: countContextNodes(nodes),
    dedupedNodeCount: countDeduped(nodes),
    inlineStyleCount: Object.keys(globalStyles).length,
    dedupedStyleCount: Object.keys(globalStyles).length,
    charCount: JSON.stringify(nodes).length
  };
}

// --- Serializers ---

function serializeFontName(font) {
  if (!font || typeof font !== 'object') return undefined;
  return { family: font.family, style: font.style };
}

function serializeColor(c, opacity) {
  if (!c) return undefined;
  const r = Math.round(c.r * 255);
  const g = Math.round(c.g * 255);
  const b = Math.round(c.b * 255);
  const a = opacity !== undefined ? opacity : c.a;
  return `#${r.toString(16).padStart(2, '0')}${g.toString(16).padStart(2, '0')}${b.toString(16).padStart(2, '0')}` +
    (a !== undefined && a < 1 ? Math.round(a * 255).toString(16).padStart(2, '0') : '');
}

function serializePaints(paints) {
  if (!paints || paints.length === 0) return undefined;
  return paints.map(p => {
    const base = { type: p.type, opacity: p.opacity !== 1 ? p.opacity : undefined };
    if (p.visible === false) base.visible = false;
    if (p.type === 'SOLID') {
      base.color = serializeColor(p.color);
    }
    if (p.type === 'GRADIENT_LINEAR' || p.type === 'GRADIENT_RADIAL' ||
        p.type === 'GRADIENT_ANGULAR' || p.type === 'GRADIENT_DIAMOND') {
      base.gradientStops = p.gradientStops ? p.gradientStops.map(s => ({
        position: s.position,
        color: serializeColor(s.color)
      })) : undefined;
      base.gradientTransform = JSON.stringify(p.gradientTransform);
    }
    if (p.type === 'IMAGE') {
      base.scaleMode = p.scaleMode;
      base.imageRef = p.imageHash || undefined;
    }
    return base;
  });
}

function serializeEffects(effects) {
  if (!effects || effects.length === 0) return undefined;
  return effects.map(e => {
    const base = { type: e.type, visible: e.visible, radius: e.radius };
    if (e.type === 'DROP_SHADOW' || e.type === 'INNER_SHADOW') {
      base.color = serializeColor(e.color);
      base.offsetX = e.offset.x;
      base.offsetY = e.offset.y;
      base.spread = e.spread || 0;
    }
    if (e.type === 'LAYER_BLUR' || e.type === 'BACKGROUND_BLUR') {
      base.radius = e.radius;
    }
    return base;
  });
}

function serializeAutoLayout(node) {
  if (node.type !== 'FRAME' && node.type !== 'COMPONENT' && node.type !== 'COMPONENT_SET' &&
      node.type !== 'INSTANCE' && node.type !== 'SECTION') return undefined;
  const layoutMode = node.layoutMode;
  if (!layoutMode || layoutMode === 'NONE') return undefined;
  return {
    layoutMode,
    primaryAxisAlignItems: node.primaryAxisAlignItems,
    counterAxisAlignItems: node.counterAxisAlignItems,
    counterAxisAlignContent: node.counterAxisAlignContent,
    itemSpacing: node.itemSpacing,
    counterAxisSpacing: node.counterAxisSpacing,
    paddingLeft: node.paddingLeft,
    paddingRight: node.paddingRight,
    paddingTop: node.paddingTop,
    paddingBottom: node.paddingBottom,
    layoutSizingHorizontal: node.layoutSizingHorizontal,
    layoutSizingVertical: node.layoutSizingVertical,
    minWidth: node.minWidth,
    maxWidth: node.maxWidth,
    minHeight: node.minHeight,
    maxHeight: node.maxHeight
  };
}

function serializeTextSegments(node) {
  if (node.type !== 'TEXT') return undefined;
  const hasMixed = node.fontSize === figma.mixed ||
    node.fontName === figma.mixed ||
    node.fills === figma.mixed ||
    node.textCase === figma.mixed ||
    node.textDecoration === figma.mixed;
  if (!hasMixed) return undefined;
  try {
    const segments = node.getStyledTextSegments(['fontSize', 'fontName', 'fills', 'textCase', 'textDecoration',
      'lineHeight', 'letterSpacing', 'hyperlink']);
    if (!segments || segments.length <= 1) return undefined;
    return segments.map(s => ({
      characters: s.characters,
      fontSize: s.fontSize,
      fontName: serializeFontName(s.fontName),
      lineHeight: s.lineHeight ? { unit: s.lineHeight.unit, value: s.lineHeight.value } : undefined,
      letterSpacing: s.letterSpacing ? { unit: s.letterSpacing.unit, value: s.letterSpacing.value } : undefined,
      textCase: s.textCase,
      textDecoration: s.textDecoration,
      fillColor: s.fills && s.fills[0] ? serializeColor(s.fills[0].color) : undefined
    }));
  } catch (e) {
    return undefined;
  }
}

function serializeNode(node, includeChildren) {
  const base = {
    id: node.id,
    name: node.name,
    type: node.type,
    visible: node.visible,
    locked: node.locked,
    x: node.x,
    y: node.y,
    width: node.width,
    height: node.height,
    rotation: node.rotation !== 0 ? node.rotation : undefined,
    opacity: node.opacity !== 1 ? node.opacity : undefined,
    blendMode: node.blendMode !== 'PASS_THROUGH' ? node.blendMode : undefined
  };

  // Fills, strokes, effects
  base.fills = serializePaints(node.fills);
  base.strokes = serializePaints(node.strokes);
  base.effects = serializeEffects(node.effects);

  // Stroke
  base.strokeWeight = node.strokeWeight;
  base.strokeAlign = node.strokeAlign;
  base.strokeCap = node.strokeCap;
  base.strokeJoin = node.strokeJoin;
  base.strokeMiterLimit = node.strokeMiterLimit;
  if (node.dashPattern && node.dashPattern.length > 0) {
    base.dashPattern = node.dashPattern[0];
  }

  // Corner radius
  base.cornerRadius = node.cornerRadius;
  if (node.cornerRadius === figma.mixed) {
    base.cornerRadii = [node.topLeftRadius, node.topRightRadius, node.bottomRightRadius, node.bottomLeftRadius];
  }

  // Auto layout
  base.autoLayout = serializeAutoLayout(node);

  // Text
  if (node.type === 'TEXT') {
    base.characters = node.characters;
    base.fontSize = node.fontSize;
    base.fontName = serializeFontName(node.fontName);
    base.lineHeight = node.lineHeight ? { unit: node.lineHeight.unit, value: node.lineHeight.value } : undefined;
    base.letterSpacing = node.letterSpacing ? { unit: node.letterSpacing.unit, value: node.letterSpacing.value } : undefined;
    base.textCase = node.textCase;
    base.textDecoration = node.textDecoration;
    base.textAutoResize = node.textAutoResize;
    base.paragraphSpacing = node.paragraphSpacing;
    base.paragraphIndent = node.paragraphIndent;
    base.segments = serializeTextSegments(node);
  }

  // Component properties
  if (node.type === 'INSTANCE') {
    base.mainComponent = node.mainComponent ? {
      id: node.mainComponent.id,
      name: node.mainComponent.name
    } : undefined;
    if (node.componentProperties) {
      base.componentProperties = Object.entries(node.componentProperties).map(([name, prop]) => ({
        id: prop.id,
        name: prop.name,
        type: prop.type,
        value: prop.value
      }));
    }
  }

  // Children
  if (includeChildren && 'children' in node && Array.isArray(node.children)) {
    base.children = node.children.map(c => serializeNode(c, true));
  }

  return base;
}

async function resolveLocal(methodName, namespace) {
  const obj = namespace || figma;
  const asyncFn = obj[methodName + 'Async'];
  if (typeof asyncFn === 'function') {
    try { return await asyncFn.call(obj); } catch { /* fall through */ }
  }
  const syncFn = obj[methodName];
  if (typeof syncFn === 'function') return syncFn.call(obj);
  return [];
}

// --- Handlers ---

const handlers = {
  ping(params) {
    return {
      serverVersion: '0.1.0',
      status: 'ok',
      sessions: [{ sessionId: 'plugin-1', active: true }]
    };
  },

  get_selection(params) {
    const page = figma.currentPage;
    const selection = page.selection;
    return {
      pageId: page.id,
      pageName: page.name,
      nodes: selection.map(n => serializeNode(n, false))
    };
  },

  get_document(params) {
    const page = figma.currentPage;
    return {
      pageId: page.id,
      pageName: page.name,
      children: page.children.map(c => serializeNode(c, true))
    };
  },

  get_node(params) {
    const nodeId = params && params.nodeId;
    if (!nodeId) throw new Error('nodeId is required');
    const node = figma.getNodeById(nodeId);
    if (!node) throw new Error(`Node '${nodeId}' not found`);
    return { node: serializeNode(node, true) };
  },

  get_metadata(params) {
    return {
      fileName: figma.root.name,
      currentPage: figma.currentPage.name,
      pages: figma.root.children
        .filter(c => c.type === 'PAGE')
        .map(p => ({ id: p.id, name: p.name }))
    };
  },

  async get_styles(params) {
    const [paintStyles, textStyles, effectStyles] = await Promise.all([
      resolveLocal('getLocalPaintStyles'),
      resolveLocal('getLocalTextStyles'),
      resolveLocal('getLocalEffectStyles')
    ]);
    return {
      paints: paintStyles.map(s => ({
        id: s.id, name: s.name, description: s.description,
        paints: serializePaints(s.paints)
      })),
      texts: textStyles.map(s => ({
        id: s.id, name: s.name, description: s.description,
        fontName: serializeFontName(s.fontName),
        fontSize: s.fontSize,
        lineHeight: s.lineHeight ? { unit: s.lineHeight.unit, value: s.lineHeight.value } : undefined,
        letterSpacing: s.letterSpacing ? { unit: s.letterSpacing.unit, value: s.letterSpacing.value } : undefined
      })),
      effects: effectStyles.map(s => ({
        id: s.id, name: s.name, description: s.description,
        effects: serializeEffects(s.effects)
      }))
    };
  },

  async get_variable_defs(params) {
    const [collections, variables] = await Promise.all([
      resolveLocal('getLocalVariableCollections', figma.variables),
      resolveLocal('getLocalVariables', figma.variables)
    ]);
    return {
      collections: (collections || []).map(c => ({
        id: c.id, name: c.name, defaultModeId: c.defaultModeId,
        modes: c.modes.map(m => ({ modeId: m.modeId, name: m.name }))
      })),
      variables: (variables || []).map(v => ({
        id: v.id, name: v.name,
        variableCollectionId: v.variableCollectionId,
        resolvedType: v.resolvedType,
        valuesByMode: v.valuesByMode,
        codeSyntax: v.codeSyntax,
        scopes: v.scopes
      }))
    };
  },

  async get_local_components(params) {
    const [components, componentSets] = await Promise.all([
      resolveLocal('getLocalComponents'),
      resolveLocal('getLocalComponentSets')
    ]);
    return {
      components: (components || []).map(c => ({
        id: c.id, name: c.name,
        componentSetId: c.parent && c.parent.type === 'COMPONENT_SET' ? c.parent.id : undefined
      })),
      componentSets: (componentSets || []).map(cs => ({
        id: cs.id, name: cs.name
      }))
    };
  },

  async render_image(params) {
    const nodeId = params && params.nodeId;
    if (!nodeId) throw new Error('nodeId is required');
    const node = await figma.getNodeByIdAsync(nodeId);
    if (!node) throw new Error(`Node '${nodeId}' not found`);
    const format = (params && params.format) || 'png';
    const scale = (params && params.scale) || 2;
    const bytes = await node.exportAsync({ format: format.toUpperCase(), scale });
    let binary = '';
    for (let i = 0; i < bytes.length; i++) binary += String.fromCharCode(bytes[i]);
    const base64 = btoa(binary);
    const mime = format === 'jpg' ? 'jpeg' : format;
    return {
      nodeId,
      format,
      scale,
      width: node.width,
      height: node.height,
      dataUrl: `data:image/${mime};base64,${base64}`,
      sizeBytes: bytes.length
    };
  },

  async get_design_context(params) {
    const nodeId = params && params.nodeId;
    const detailStr = (params && params.detail) || 'full';
    const maxDepth = (params && params.maxDepth) || -1;
    const dedupe = params && params.dedupeComponents !== undefined ? params.dedupeComponents : true;

    const detail = { minimal: 0, compact: 1, full: 2 }[detailStr];
    if (detail === undefined) throw new Error(`Invalid detail '${detailStr}'. Use minimal, compact, or full.`);

    let pages;
    if (nodeId) {
      const node = await figma.getNodeByIdAsync(nodeId);
      if (!node) throw new Error(`Node '${nodeId}' not found`);
      pages = 'children' in node && Array.isArray(node.children) ? node.children : [node];
    } else {
      pages = figma.root.children.filter(c => c.type === 'PAGE');
    }

    const seenComponents = new Set();
    const globalStyles = {};
    const contextNodes = pages.map(p => serializeContextNode(p, detail, maxDepth, 0, dedupe, seenComponents, globalStyles));

    // Build section plan from top-level frames/sections
    const sections = [];
    for (const page of pages) {
      if (!('children' in page) || !Array.isArray(page.children)) continue;
      for (const child of page.children) {
        if (child.type === 'FRAME' || child.type === 'SECTION' || child.type === 'GROUP' ||
            child.type === 'COMPONENT' || child.type === 'COMPONENT_SET' || child.type === 'INSTANCE') {
          sections.push({
            name: child.name,
            nodeId: child.id,
            type: child.type,
            childCount: child.children ? child.children.length : 0
          });
        }
      }
    }

    const metrics = computeContextMetrics(contextNodes, globalStyles);

    return {
      nodes: contextNodes,
      sectionPlan: { sections, note: null },
      globalVars: { styles: globalStyles },
      metrics
    };
  }
};

// --- Message Dispatch ---

figma.ui.onmessage = (msg) => {
  if (!msg || msg.tag !== BRIDGE_TAG) return;

  if (msg.kind === 'tool-call') {
    const handler = handlers[msg.method];
    if (!handler) {
      figma.ui.postMessage(createToolError(msg.id, 'METHOD_NOT_FOUND', `Unknown method '${msg.method}'`));
      return;
    }

    try {
      const result = handler(msg.params);
      // Handle promise results
      if (result && typeof result.then === 'function') {
        result.then(
          value => figma.ui.postMessage(createToolResult(msg.id, value)),
          err => figma.ui.postMessage(createToolError(msg.id, 'INTERNAL_ERROR', err.message || String(err)))
        );
      } else {
        figma.ui.postMessage(createToolResult(msg.id, result));
      }
    } catch (err) {
      figma.ui.postMessage(createToolError(msg.id, 'INTERNAL_ERROR', err.message || String(err)));
    }
  }

  if (msg.kind === 'control') {
    if (msg.action === 'minimize') {
      figma.ui.hide();
    }
    if (msg.action === 'resize' && msg.width && msg.height) {
      figma.ui.resize(msg.width, msg.height);
    }
    if (msg.action === 'refresh-context') {
      emitContext();
    }
  }
};
