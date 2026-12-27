import assert from 'node:assert/strict';
import { mkdtempDisposableSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import test from 'node:test';
import { traceability } from './contract-maps.mjs';
import { frontendMap } from './frontend-map.mjs';

test('a single route resolves imported JSX aliases and keeps unrelated declarations unassigned', () => {
  const dir = mkdtempDisposableSync(path.join(tmpdir(), 'planner-routes-'));
  try {
    writeFileSync(path.join(dir.path, 'App.tsx'), `
      import Screen from './Page';
      export const app = <Route path="/inbox" element={<Screen />} />;
    `);
    writeFileSync(path.join(dir.path, 'Page.tsx'), `
      /** @requirement EX-01 */
      const Button = () => <button />;
      export default function Page() { return <><Button /><Button /></>; }
      /** @requirement EX-02 */
      function Other() {}
    `);
    const map = frontendMap(dir.path, dir.path);
    assert.deepEqual(map.screens[0].bindings.map(b => b.symbol), ['Button']);
    assert.deepEqual(map.unassigned.map(b => b.symbol), ['Other']);
  } finally {
    dir.remove();
  }
});

test('task bindings follow the screen entry and imported control without leaking into other planner sections', () => {
  const root = path.resolve(import.meta.dirname, '../../..');
  const { screens, redirects, unassigned } = frontendMap(root, path.resolve(import.meta.dirname, '../src'));
  const tasks = screens.find(screen => screen.route === '/planner/tasks');
  assert.equal(tasks.entry, 'TaskBrowser');
  assert.ok(tasks.bindings.some(b => b.symbol === 'selectColor' && b.requirements.includes('TASK-COLOR-03')));
  assert.ok(tasks.bindings.some(b => b.symbol === 'TaskColorControl' && b.requirements.includes('TASK-COLOR-07')));
  for (const route of ['/planner/goals', '/planner/notes']) {
    assert.ok(!screens.find(s => s.route === route).bindings.some(b => b.symbol === 'selectColor'));
  }
  assert.ok(!unassigned.some(b => b.symbol === 'TaskColorControl'));
  assert.ok(redirects.some(r => r.route === '/planner' && r.to === tasks.route));
  assert.equal(screens.find(s => s.route === '/chat').renderedByLayout, true);
});

const spec = { source: 'spec.md', text: '### Requirement: EX-01 Save\r\n### Requirement: EX-02 Read' };
const frontend = { screens: [{ route: '/tasks', bindings: [
  { symbol: 'save', source: 'page.tsx', line: 4, requirements: ['EX-01'] },
] }], unassigned: [] };

test('links explicit references, keeps gaps and distinguishes comments from assertion strings', () => {
  const { requirements, unresolved } = traceability([spec], frontend,
    { paths: { '/tasks': { post: { description: 'Save [EX-01] [EX-01]' } } } },
    { tools: [{ name: 'save', description: 'Save [EX-01] [EX-99]' }] },
    [{ source: 'Tests.cs', text: '[Fact] // EX-01\npublic void EX_01_Saves()\nAssert.Contains("[EX-02]", result);' }]);
  assert.deepEqual(requirements['EX-01'], {
    title: 'Save', spec: 'spec.md', line: 1, http: ['POST /tasks'], mcp: ['save'],
    frontend: [{ route: '/tasks', symbol: 'save', source: 'page.tsx', line: 4 }],
    tests: [{ source: 'Tests.cs', line: 1 }, { source: 'Tests.cs', line: 2 }],
  });
  assert.deepEqual(requirements['EX-02'].tests, []);
  assert.equal(requirements['EX-02'].line, 2);
  assert.deepEqual(unresolved, [{ id: 'EX-99', kind: 'mcp', value: 'save' }]);
});

test('rejects duplicate requirement IDs', () => {
  assert.throws(() => traceability([spec, spec]), /Duplicate requirement EX-01/);
});
