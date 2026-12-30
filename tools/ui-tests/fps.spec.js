const { test, expect } = require('@playwright/test');

// The frame rate (FPS) metric: the agent sends pc.fps with the rate, the title of the program in front and a state.

async function show(page, language) {
  await page.goto('/panel/style.css');
  await page.evaluate((language) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, rules: [], shortcuts: [],
      display: { language },
      pages: [{ id: 'fps', title: 'FPS', widgets: [{ id: 'f', type: 'stat', x: 0, y: 0, w: 4, h: 3, options: { metric: 'fps' } }] }] }));
  }, language);
  await page.goto('/panel/');
  await expect(page.locator('.w-stat')).toBeVisible();
}

/** A state from the agent with this frame rate; its ts stays ahead of the demo's own states. */
const report = (page, fps) => page.evaluate(async (fps) => {
  const m = await import('/panel/main.js');
  m.applyState({ ...m.D.state, ts: Date.now() + 8000, pc: { ...m.D.state.pc, fps } });
}, fps);

test('the tile shows the frame rate and the program in front', async ({ page }) => {
  await show(page, 'en');
  const tile = page.locator('.w-stat');
  await report(page, { value: 144, app: 'Night Drive', state: 'ok' });
  await expect(tile).toContainText('144');
  await expect(tile.locator('.t-label')).toHaveText('FPS');
  await expect(tile.locator('.t-sub')).toHaveText('Night Drive');
});

test('it says when nothing draws or Windows refused the trace', async ({ page }) => {
  await show(page, 'en');
  const sub = page.locator('.w-stat .t-sub');
  await report(page, { value: null, app: null, state: 'ok' });
  await expect(sub).toHaveText('No game in front');
  await report(page, { value: null, app: null, state: 'denied' });
  await expect(sub).toHaveText('needs permission');
});

test('the lines are in Brazilian Portuguese', async ({ page }) => {
  await show(page, 'pt-BR');
  await report(page, { value: null, app: null, state: 'denied' });
  await expect(page.locator('.w-stat .t-sub')).toHaveText('precisa de permissão');
});
