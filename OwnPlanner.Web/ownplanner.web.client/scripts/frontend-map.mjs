import path from 'node:path';
import ts from 'typescript';

function walk(node, visit) {
  visit(node);
  ts.forEachChild(node, child => walk(child, visit));
}

function tags(node, name) {
  return [...new Set(ts.getJSDocTags(node)
    .filter(tag => tag.tagName.text === name)
    .map(tag => tag.comment?.trim()))];
}

function attribute(element, key) {
  return element.attributes.properties.find(prop => prop.name?.text === key)?.initializer;
}

function readRoutes(app, resolve) {
  const routes = new Map();
  const pages = new Map();
  const redirects = [];
  walk(app, node => {
    if (!ts.isJsxSelfClosingElement(node) && !ts.isJsxOpeningElement(node)) return;
    if (node.tagName.getText() !== 'Route' || !attribute(node, 'path')) return;
    const route = attribute(node, 'path').text;
    const element = attribute(node, 'element')?.expression;
    if (!route || !element) throw new Error('Expected a literal route with an element in App.tsx');
    if (element.kind === ts.SyntaxKind.NullKeyword) {
      routes.set(route, { route, page: null, renderedByLayout: true, bindings: [] });
      return;
    }
    const page = ts.isJsxElement(element) ? element.openingElement : element;
    if (!page.tagName) throw new Error('Unsupported route element for ' + route);
    if (page.tagName.getText() === 'Navigate') {
      redirects.push({ route, to: attribute(page, 'to')?.text });
    } else {
      const declaration = resolve(page.tagName);
      if (declaration) pages.set(declaration, pages.has(declaration) ? null : route);
      routes.set(route, { route, page: page.tagName.getText(), section: attribute(page, 'section')?.text, bindings: [] });
    }
  });
  if (!routes.size) throw new Error('No screens found in App.tsx');
  return { routes, redirects, pages };
}

export function frontendMap(root, src) {
  const files = ts.sys.readDirectory(src, ['.ts', '.tsx']).sort();
  const program = ts.createProgram(files, {
    target: ts.ScriptTarget.ESNext, moduleResolution: ts.ModuleResolutionKind.Bundler, jsx: ts.JsxEmit.ReactJSX,
  });
  const checker = program.getTypeChecker();
  const sources = new Set(files.map(file => program.getSourceFile(file)));
  function resolve(tag) {
    let symbol = checker.getSymbolAtLocation(tag);
    if (symbol?.flags & ts.SymbolFlags.Alias) symbol = checker.getAliasedSymbol(symbol);
    const declaration = symbol?.valueDeclaration;
    return declaration && sources.has(declaration.getSourceFile()) ? declaration : undefined;
  }
  const { routes, redirects, pages } = readRoutes(program.getSourceFile(path.join(src, 'App.tsx')), resolve);
  const bindings = new Map();
  const entries = new Map();

  for (const sourceFile of sources) {
    walk(sourceFile, node => {
      if (!ts.isVariableStatement(node) && !ts.isFunctionDeclaration(node) && !ts.isMethodDeclaration(node)) return;
      const requirements = tags(node, 'requirement');
      const screens = tags(node, 'screen');
      if (!requirements.length && !screens.length) return;
      const declaration = ts.isVariableStatement(node) ? node.declarationList.declarations[0] : node;
      const symbol = declaration.name?.getText();
      const source = path.relative(root, sourceFile.fileName).split(path.sep).join('/');
      const line = sourceFile.getLineAndCharacterOfPosition(node.getStart()).line + 1;
      if (!symbol || requirements.some(id => !id || /\s/.test(id))) {
        throw new Error('Invalid requirement binding at ' + source + ':' + line);
      }
      if (requirements.length) bindings.set(declaration, { symbol, source, line, requirements });
      for (const route of screens) {
        if (!routes.has(route)) throw new Error('Unknown @screen ' + route + ' in ' + source);
        if (entries.has(route)) throw new Error('Duplicate @screen ' + route);
        entries.set(route, declaration);
        routes.get(route).entry = symbol;
      }
    });
  }

  // A shared page can render unrelated sections. Only assign its bindings via explicit screen roots.
  for (const [page, route] of pages) {
    if (route && !entries.has(route)) entries.set(route, page);
  }
  const unassigned = new Set(bindings.values());
  for (const [route, entry] of entries) {
    const seen = new Set();
    function collect(component) {
      if (seen.has(component)) return;
      seen.add(component);
      walk(component, node => {
        const binding = bindings.get(node);
        if (binding) {
          routes.get(route).bindings.push(binding);
          unassigned.delete(binding);
        }
        if (!ts.isJsxSelfClosingElement(node) && !ts.isJsxOpeningElement(node)) return;
        const child = resolve(node.tagName);
        if (child) collect(child);
      });
    }
    collect(entry);
  }
  return { screens: [...routes.values()], redirects, unassigned: [...unassigned] };
}
