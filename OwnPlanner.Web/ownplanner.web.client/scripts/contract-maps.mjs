import { globSync, readFileSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { frontendMap } from './frontend-map.mjs';

const root = path.resolve(import.meta.dirname, '../../..');
const output = path.join(root, 'TestResults/Contracts');
const read = file => readFileSync(file, 'utf8');
const readContract = name => JSON.parse(read(path.join(output, name)));
const writeContract = (name, data) => writeFileSync(path.join(output, name), JSON.stringify(data, null, 2) + '\n');

function sources(pattern) {
  return globSync(pattern, { cwd: root, exclude: ['**/bin/**', '**/obj/**'] })
    .map(file => file.split(path.sep).join('/')).sort()
    .map(source => ({ source, text: read(path.join(root, source)) }));
}

function idsInDescription(description = '') {
  return new Set([...description.matchAll(/\[([A-Z][A-Z0-9-]*-\d+)\]/g)].map(match => match[1]));
}

export function traceability(specs, frontend, api, catalog, tests) {
  const requirements = new Map();
  for (const { source, text } of specs) {
    for (const [index, line] of text.split(/\r?\n/).entries()) {
      if (!line.startsWith('### Requirement: ')) continue;
      const match = /^### Requirement: ([A-Z][A-Z0-9-]*-\d+)\s+(.+)$/.exec(line);
      if (!match) throw new Error('Missing requirement ID at ' + source + ':' + (index + 1));
      const [, id, title] = match;
      if (requirements.has(id)) throw new Error('Duplicate requirement ' + id + ' in ' + source);
      requirements.set(id, { title, spec: source, line: index + 1, frontend: [], http: [], mcp: [], tests: [] });
    }
  }

  const unresolved = [];
  function link(id, kind, value) {
    const row = requirements.get(id);
    if (row) row[kind].push(value);
    else unresolved.push({ id, kind, value });
  }

  for (const screen of [...frontend.screens, { route: null, bindings: frontend.unassigned }]) {
    for (const { requirements: ids, ...binding } of screen.bindings) {
      for (const id of ids) link(id, 'frontend', { route: screen.route, ...binding });
    }
  }
  for (const [url, operations] of Object.entries(api.paths)) {
    for (const [method, operation] of Object.entries(operations)) {
      if (!/^(get|put|post|delete|patch|head|options|trace)$/.test(method)) continue;
      for (const id of idsInDescription(operation.description)) link(id, 'http', method.toUpperCase() + ' ' + url);
    }
  }
  for (const tool of catalog.tools) {
    for (const id of idsInDescription(tool.description)) link(id, 'mcp', tool.name);
  }

  // Record source references only. Never copy test bodies, fixtures or execution logs into the archive.
  for (const { source, text } of tests) {
    for (const [index, line] of text.split(/\r?\n/).entries()) {
      const comment = line.match(/(?:^|\s)\/\/\s*(.*)/)?.[1] ?? '';
      const ids = new Set(comment.match(/\b[A-Z][A-Z0-9-]*-\d+\b/g));
      const name = line.match(/\bpublic\s+(?:async\s+)?(?:void|Task|ValueTask)\s+(\w+)\s*\(/)?.[1];
      if (name) {
        for (const id of requirements.keys()) {
          if (('_' + name + '_').includes('_' + id.replaceAll('-', '_') + '_')) ids.add(id);
        }
      }
      for (const id of ids) link(id, 'tests', { source, line: index + 1 });
    }
  }
  return { requirements: Object.fromEntries(requirements), unresolved };
}

if (import.meta.main) {
  const frontend = frontendMap(root, path.resolve(import.meta.dirname, '../src'));
  const matrix = traceability(sources('openspec/specs/*/spec.md'), frontend,
    readContract('openapi.json'), readContract('mcp-tools.json'), sources('OwnPlanner.*.Tests/**/*.cs'));
  writeContract('frontend-map.json', frontend);
  writeContract('traceability.json', matrix);
  console.log(frontend.screens.length, 'screens,', Object.keys(matrix.requirements).length,
    'requirements,', matrix.unresolved.length, 'unresolved references');
}
