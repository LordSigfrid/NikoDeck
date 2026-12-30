// The Lights widget: how each light is set, the switch and the sliders behind the widget's own option, and Settings ›
// Connections › Lights. The demo answers as the agent would, from made-up lights.
const { test, expect } = require('@playwright/test');

const LIGHTS = { enabled: true, elgato: [{ id: 'key-light', name: 'Key Light', host: '192.168.1.80', port: 9123 }, { id: 'fill-light', name: 'Fill Light', host: '192.168.1.81', port: 9123 }] };
const config = (options = {}, { lights = LIGHTS, language = 'en', size = { w: 5, h: 6 } } = {}) => ({
  night: { enabled: false }, rules: [], shortcuts: [], display: { language }, lights,
  pages: [{ id: 'one', title: 'One', widgets: [{ id: 'l', type: 'lights', x: 0, y: 0, ...size, options }] }],
});
async function open(page, cfg, at = '/panel/') {
  await page.goto('/panel/');
  await page.evaluate((c) => { localStorage.clear(); localStorage.setItem('pb-demo-config', JSON.stringify(c)); }, cfg);
  await page.goto(at);
  await page.reload();
}
const row = (page, name) => page.locator('.w-lights .lt-row', { hasText: name });
const slide = (locator, value) => locator.evaluate((el, v) => { el.value = v; for (const type of ['input', 'change']) el.dispatchEvent(new Event(type, { bubbles: true })); }, String(value));
const saved = (page) => page.evaluate(() => JSON.parse(localStorage.getItem('pb-demo-lights') || '{}'));

test('without the option the widget only shows the lights', async ({ page }) => {
  await open(page, config());
  await expect(row(page, 'Key Light')).toContainText('On · 42% · 4700 K');
  await expect(row(page, 'Fill Light')).toContainText('Off · 20% · 3400 K');
  await expect(page.locator('.w-lights').locator('button, input')).toHaveCount(0);
});

test('the option brings a switch and the sliders, and a change goes to that light only', async ({ page }) => {
  await open(page, config({ control: true }));
  const fill = row(page, 'Fill Light'), toggle = fill.getByRole('button');
  await expect(toggle).toHaveAttribute('aria-pressed', 'false');
  await toggle.click();
  await expect(toggle).toHaveAttribute('aria-pressed', 'true');
  await slide(fill.getByLabel('Brightness'), 75);
  await expect(fill.locator('.lt-value').first()).toHaveText('75%');
  await expect.poll(async () => (await saved(page))['fill-light']?.brightness).toBe(75);
  await slide(fill.getByLabel('Color temperature'), 6500);
  await expect.poll(() => saved(page)).toMatchObject({ 'fill-light': { on: true, brightness: 75, temperature: 6500 }, 'key-light': { on: true, brightness: 42, temperature: 4700 } });
});

test('a refused change says so and the old state comes back', async ({ page }) => {
  await open(page, config({ control: true }));
  const key = row(page, 'Key Light');
  await expect(key.getByRole('button')).toHaveAttribute('aria-pressed', 'true');
  await page.evaluate(() => {
    const real = window.fetch.bind(window);
    window.fetch = (url, init) => (String(url).includes('/lights/set/') ? Promise.resolve(new Response('{"code":"refused"}', { status: 502 })) : real(url, init));
  });
  await slide(key.getByLabel('Brightness'), 90);
  await expect(page.getByText('The light did not take the change')).toBeVisible();
  await expect(key.getByLabel('Brightness')).toHaveValue('42');
});

test('a change the computer never answers does not hold the widget', async ({ page }) => {
  await page.clock.install();
  await open(page, config({ control: true }));
  const key = row(page, 'Key Light').getByRole('button'), fill = row(page, 'Fill Light').getByRole('button');
  await expect(fill).toHaveAttribute('aria-pressed', 'false');
  await page.evaluate(() => {
    const real = window.fetch.bind(window);
    let first = true;
    window.fetch = (url, init) => {
      if (!String(url).includes('/lights/set/') || !first) return real(url, init);
      first = false; // the headers come, the rest never does
      return Promise.resolve(new Response(new ReadableStream({}), { headers: { 'Content-Type': 'application/json' } }));
    };
  });
  await key.click();
  await page.clock.runFor(10_500);
  await expect(page.getByText('The PC did not answer')).toBeVisible();
  await fill.click();
  await expect(fill).toHaveAttribute('aria-pressed', 'true');
});

test('a change without an answer holds its own light only', async ({ page }) => {
  await open(page, config({ control: true }));
  const key = row(page, 'Key Light').getByRole('button'), fill = row(page, 'Fill Light').getByRole('button');
  await expect(key).toBeEnabled();
  await page.evaluate(() => {
    const real = window.fetch.bind(window);
    window.__fill = { state: 'connected', on: false, brightness: 10, temperature: 4000 };
    window.__set = [];
    window.fetch = (url, init) => {
      const u = String(url);
      if (u.includes('/lights/set/')) { window.__set.push(u.match(/set\/([^?]+)/)[1]); return new Promise(() => {}); }
      if (/\/lights$/.test(u)) return Promise.resolve(new Response(JSON.stringify({ enabled: true, lights: [
        { id: 'key-light', name: 'Key Light', state: 'connected', on: false, brightness: 77, temperature: 4000 }, { id: 'fill-light', name: 'Fill Light', ...window.__fill }] }), { headers: { 'Content-Type': 'application/json' } }));
      return real(url, init);
    };
  });
  await expect(row(page, 'Key Light').getByLabel('Brightness')).toHaveValue('77', { timeout: 10_000 });
  await slide(row(page, 'Key Light').getByLabel('Brightness'), 30);
  await page.evaluate(() => { window.__fill.brightness = 55; });
  await expect(row(page, 'Fill Light').getByLabel('Brightness')).toHaveValue('55', { timeout: 8_000 }); // still follows its light
  await expect(row(page, 'Key Light').getByLabel('Brightness')).toHaveValue('30'); // not pulled back while its change is on the way
  await key.click();
  await fill.click();
  expect(await page.evaluate(() => window.__set)).toEqual(['key-light', 'fill-light']);
});

test('a drag is for the light it began on, also when another one takes its place meanwhile', async ({ page }) => {
  await open(page, config({ control: true }));
  await expect(row(page, 'Key Light').getByRole('button')).toBeEnabled();
  await page.evaluate(() => {
    const real = window.fetch.bind(window);
    window.__light = { target: 'old', name: 'Old Light' };
    window.__targets = [];
    window.fetch = (url, init) => {
      const u = String(url), json = (o) => Promise.resolve(new Response(JSON.stringify(o), { headers: { 'Content-Type': 'application/json' } }));
      if (u.includes('/lights/set/')) { window.__targets.push(new URL(u, location.href).searchParams.get('target')); return json({ ok: true }); }
      if (/\/lights$/.test(u)) return json({ enabled: true, configured: true, lights: [{ id: 'key-light', state: 'connected', on: true, brightness: 50, temperature: 4000, ...window.__light }] });
      return real(url, init);
    };
  });
  const bar = row(page, 'Light').getByLabel('Brightness');
  await expect(row(page, 'Old Light')).toBeVisible({ timeout: 10_000 });
  await bar.dispatchEvent('pointerdown');
  await page.evaluate(() => { window.__light = { target: 'new', name: 'New Light' }; });
  await expect(row(page, 'New Light')).toBeVisible({ timeout: 10_000 });
  await bar.press('ArrowRight'); // a key sends a change of its own and does not end the drag
  await expect.poll(() => page.evaluate(() => window.__targets)).toEqual(['old']);
  await bar.dispatchEvent('pointerup');
  await slide(bar, 80);
  await expect.poll(() => page.evaluate(() => window.__targets)).toEqual(['old', 'old']);
  await slide(bar, 60); // the next one is for the light on the screen
  await expect.poll(() => page.evaluate(() => window.__targets)).toEqual(['old', 'old', 'new']);
  // let go beside the slider, as a mouse can: the drag is over and the slider follows its light again
  await bar.dispatchEvent('pointerdown');
  await page.locator('body').dispatchEvent('pointerup');
  await page.evaluate(() => { window.__light.brightness = 33; });
  await expect(bar).toHaveValue('33', { timeout: 10_000 });
});

test('one light by its name, and a word for each thing that is missing', async ({ page }) => {
  await open(page, config({ light: 'fill light' }));
  await expect(page.locator('.w-lights .lt-row')).toHaveCount(1);
  for (const [cfg, text] of [
    [config({ light: 'Nobody' }), 'No light with this name'],
    [config({}, { lights: { enabled: true, elgato: [] } }), 'Add a light in Settings'],
    [config({}, { lights: { ...LIGHTS, enabled: false } }), 'Turn on the lights in Settings'],
  ]) {
    await open(page, cfg);
    await expect(page.locator('.w-lights')).toContainText(text);
  }
});

test('a light that cannot be reached shows no old values', async ({ page }) => {
  await open(page, config({ control: true }));
  await expect(row(page, 'Key Light').getByLabel('Brightness')).toBeVisible();
  await page.evaluate(() => {
    const real = window.fetch.bind(window);
    window.fetch = (url, init) => (/\/lights$/.test(String(url)) ? Promise.resolve(new Response(JSON.stringify({ enabled: true, lights: [
      { id: 'key-light', name: 'Key Light', state: 'error', errorKind: 'network', on: null, brightness: null, temperature: null }] }), { headers: { 'Content-Type': 'application/json' } })) : real(url, init));
  });
  await expect(row(page, 'Key Light')).toContainText('can\'t be reached', { timeout: 10_000 });
  await expect(row(page, 'Key Light').getByRole('button')).toBeDisabled();
  await expect(row(page, 'Key Light').locator('input:visible')).toHaveCount(0);
});

test('Settings adds, tests and saves a light', async ({ page }) => {
  await open(page, config({}, { lights: { enabled: false, elgato: [] } }), '/settings/#s/connections/lights');
  const card = page.locator('#lightsCard');
  await expect(card).toBeVisible();
  await card.locator('#lightsAdd').click();
  const light = card.locator('.elgato-light');
  await light.getByLabel('Name').fill('Desk');
  await light.getByLabel('IP address').fill('192.168.1.90');
  await light.getByRole('button', { name: 'Test' }).click();
  await expect(light.getByRole('status')).toHaveText('Found: Elgato Key Light Air');
  await page.locator('#save').click();
  await expect.poll(() => page.evaluate(() => JSON.parse(localStorage.getItem('pb-demo-config')).lights.elgato)).toMatchObject([{ name: 'Desk', host: '192.168.1.90', port: 9123 }]);
});

test('two new lights with the same name are two lights in the demo, and keep their ids', async ({ page }) => {
  const light = (name, host) => ({ name, host, port: 9123 });
  const save = (elgato) => page.evaluate(async (elgato) => {
    const cfg = await (await fetch('/api/settings')).json();
    cfg.lights = { enabled: true, elgato };
    await fetch('/api/settings', { method: 'PUT', headers: { 'X-Config-Version': String((await (await fetch('/api/config')).json()).version) }, body: JSON.stringify(cfg) });
    return JSON.parse(localStorage.getItem('pb-demo-config')).lights.elgato;
  }, elgato);
  await open(page, config({ control: true }), '/settings/#s/connections/lights');
  const kept = await save([light('Desk', '192.168.1.2'), light('Desk', '192.168.1.3'), light('Света', '192.168.1.4'), light('Лампа', '192.168.1.5')]);
  expect(kept.map((l) => l.id)).toEqual(['desk', 'desk-2', 'light', 'light-2']);
  kept[0].name = 'Window';
  expect((await save([light('Desk', '192.168.1.6'), ...kept])).map((l) => l.id)).toEqual(['desk-3', 'desk', 'desk-2', 'light', 'light-2']);
  // an id the agent would not take is replaced, and a long name gives one it takes
  const odd = await save([{ ...light('Desk', '192.168.1.2'), id: 'Not An Id' }, { ...light('Shelf', '192.168.1.3'), id: 'x'.repeat(49) }, light('a'.repeat(60), '192.168.1.4')]);
  expect(odd.map((l) => l.id)).toEqual(['desk', 'shelf', 'a'.repeat(40)]);
  await save(kept);
  await page.goto('/panel/');
  await expect(page.locator('.w-lights .lt-row')).toHaveCount(4);
});

test('Settings connects a Hue bridge after a press of its button, and forgets it', async ({ page }) => {
  await open(page, config({ control: true }), '/settings/#s/connections/lights');
  const card = page.locator('#lightsCard'), state = card.locator('#hueState');
  await card.getByLabel('Philips Hue: IP address').fill('192.168.1.50');
  await card.getByRole('button', { name: 'Connect the bridge' }).click();
  await expect(state).toHaveText('Press the round button on the bridge, then connect again.');
  await expect(card.getByRole('button', { name: 'Forget this bridge' })).toBeHidden();
  await card.getByRole('button', { name: 'Connect the bridge' }).click();
  await expect(state).toHaveText('Connected');
  await page.reload();
  await expect(card.getByLabel('Philips Hue: IP address')).toHaveValue('192.168.1.50');
  await card.getByRole('button', { name: 'Forget this bridge' }).click();
  await expect(card.getByRole('button', { name: 'Forget this bridge' })).toBeHidden();
});

test('drawing the form again while a Hue bridge is being connected does not lose the answer', async ({ page }) => {
  await open(page, config({ control: true }), '/settings/#s/connections/lights');
  const card = page.locator('#lightsCard'), state = card.locator('#hueState');
  await expect(card.getByRole('button', { name: 'Connect the bridge' })).toBeEnabled();
  await page.evaluate(() => {
    const real = window.fetch;
    const answer = (x) => new Response(JSON.stringify(x), { headers: { 'Content-Type': 'application/json' } });
    window.fetch = (url, o) => !String(url).startsWith('/api/lights/hue') ? real(url, o)
      : o.method === 'POST' ? new Promise((done) => { window.connected = () => done(answer({ paired: true, host: '192.168.1.50', errorKind: null })); })
        : Promise.resolve(answer({ paired: false, host: null, errorKind: null }));
  });
  await card.getByRole('button', { name: 'Connect the bridge' }).click();
  await page.evaluate(() => huePairing('GET'));
  await expect(card.getByRole('button', { name: 'Connect the bridge' })).toBeDisabled();
  await page.evaluate(() => window.connected());
  await expect(state).toHaveText('Connected');
  await expect(card.getByRole('button', { name: 'Forget this bridge' })).toBeVisible();
});

test('a Hue light has its own range, and one without a color temperature has no slider for it', async ({ page }) => {
  await open(page, config({ control: true }));
  await page.evaluate(() => localStorage.setItem('pb-demo-hue', JSON.stringify({ on: true, host: '192.168.1.50' })));
  await page.reload();
  const sofa = row(page, 'Sofa').getByLabel('Color temperature');
  await expect(sofa).toHaveValue('2700');
  await expect(sofa).toHaveAttribute('min', '2000');
  await expect(row(page, 'Key Light').getByLabel('Color temperature')).toHaveAttribute('min', '2900');
  await expect(row(page, 'Shelf').getByLabel('Color temperature')).toBeHidden();
  await slide(sofa, 2200);
  await expect.poll(async () => (await saved(page))['hue:sofa']?.temperature).toBe(2200);
});

test('a bridge that fails is one row that says why, also for a widget that shows one of its lights', async ({ page }) => {
  for (const light of ['', 'Sofa']) {
    await open(page, config({ light, control: true }));
    await page.evaluate((lights) => {
      const real = window.fetch.bind(window);
      window.fetch = (url, init) => (/\/api\/lights(\?|$)/.test(String(url)) ? Promise.resolve(new Response(JSON.stringify(lights), { headers: { 'Content-Type': 'application/json' } })) : real(url, init));
    }, { enabled: true, configured: true, lights: [{ id: 'hue:', name: 'Philips Hue', state: 'error', errorKind: 'hueAgain', on: null, brightness: null, temperature: null, target: '' }] });
    await expect(row(page, 'Philips Hue')).toContainText('Connect it again in Settings', { timeout: 8000 });
    await expect(row(page, 'Philips Hue').getByRole('button')).toBeDisabled();
  }
});

test('the widget speaks the chosen language', async ({ page }) => {
  await open(page, config({ control: true }, { language: 'de' }));
  await expect(row(page, 'Key Light').getByLabel('Farbtemperatur')).toBeVisible();
  await expect(row(page, 'Key Light')).toContainText('An');
});

const RGB = { ...LIGHTS, openRgb: { enabled: true, port: 6742 } };

test('an OpenRGB device has a switch, and one that cannot be switched on says why', async ({ page }) => {
  await open(page, config({ control: true }, { lights: RGB }));
  const keyboard = row(page, 'Keyboard').locator('.lt-head'), memory = row(page, 'Memory');
  await expect(keyboard).toHaveAttribute('aria-pressed', 'true');
  await expect(row(page, 'Keyboard').getByLabel('Brightness')).toBeHidden();
  await keyboard.click();
  await expect(keyboard).toHaveAttribute('aria-pressed', 'false');
  await expect(memory).toContainText('Off · NikoDeck did not switch this off. Choose a color to switch it on');
  await expect(memory.locator('.lt-head')).toBeDisabled();
  expect(await memory.locator('.lt-state').evaluate((el) => el.scrollHeight - el.clientHeight)).toBeLessThanOrEqual(1); // all of it can be read
});

test('a tap on a color sets it, and switches on what could not be switched on', async ({ page }) => {
  await open(page, config({ control: true }, { lights: RGB, size: { w: 6, h: 8 } }));
  const keyboard = row(page, 'Keyboard').getByRole('group', { name: 'Color' }), memory = row(page, 'Memory');
  await expect(keyboard.getByRole('button', { pressed: true })).toHaveAccessibleName('Purple');
  await keyboard.getByRole('button', { name: 'Red' }).click();
  await expect(keyboard.getByRole('button', { pressed: true })).toHaveAccessibleName('Red');
  await memory.getByRole('button', { name: 'Blue' }).click();
  await expect(memory.locator('.lt-head')).toBeEnabled();
  await expect(memory.locator('.lt-head')).toHaveAttribute('aria-pressed', 'true');
  await expect(row(page, 'Key Light').getByRole('group', { name: 'Color' })).toBeHidden(); // an Elgato light has none
  const size = await keyboard.getByRole('button').first().boundingBox();
  expect(Math.min(size.width, size.height)).toBeGreaterThanOrEqual(44);
});

test('a widget without the option has no colors, and a Hue color lamp trades its white for one', async ({ page }) => {
  await open(page, config());
  await page.evaluate(() => localStorage.setItem('pb-demo-hue', JSON.stringify({ on: true, host: '192.168.1.50' })));
  await page.reload();
  await expect(row(page, 'Sofa')).toBeVisible();
  await expect(page.locator('.lt-color')).toHaveCount(0);
  await open(page, config({ control: true }));
  await page.evaluate(() => localStorage.setItem('pb-demo-hue', JSON.stringify({ on: true, host: '192.168.1.50' })));
  await page.reload();
  const sofa = row(page, 'Sofa');
  await sofa.getByRole('button', { name: 'Green' }).click();
  await expect(sofa.getByLabel('Color temperature')).toBeHidden();
  await sofa.getByRole('button', { name: 'White' }).click();
  await expect(sofa.getByLabel('Color temperature')).toHaveValue('4000');
  await expect(row(page, 'Shelf').locator('.lt-colors')).toBeHidden();
});

test('a saved profile is loaded with a tap, by its id', async ({ page }) => {
  await open(page, config({ control: true }, { lights: RGB }));
  const group = page.getByRole('group', { name: 'Profiles' });
  await expect(group.getByRole('button')).toHaveText(['Evening', 'Work']);
  await group.getByRole('button', { name: 'Work' }).click();
  await expect.poll(() => page.evaluate(() => JSON.parse(localStorage.getItem('pb-demo-light-profile')))).toBe('rgb:work');
});

test('profiles are not offered by a widget that only shows the lights, or that is for one light', async ({ page }) => {
  await open(page, config({}, { lights: RGB }));
  await expect(row(page, 'Memory')).toContainText('Off');
  await expect(row(page, 'Memory')).not.toContainText('OpenRGB');
  await expect(page.locator('.lt-profiles')).toHaveCount(0);
  await open(page, config({ control: true, light: 'keyboard' }, { lights: RGB }));
  await expect(row(page, 'Keyboard')).toBeVisible();
  await expect(page.locator('.lt-row')).toHaveCount(1);
  await expect(page.locator('.lt-profiles')).toHaveCount(0);
});

test('OpenRGB is switched on with its port in Settings, and is off at first', async ({ page }) => {
  await open(page, config({}), '/settings/#s/connections/lights');
  const card = page.locator('#lightsCard');
  await expect(card.getByLabel('Read OpenRGB on this computer')).not.toBeChecked();
  await card.locator('label.switch', { has: page.locator('[data-bind="lights.openRgb.enabled"]') }).click();
  await card.locator('#openRgbPort').fill('6800');
  await page.locator('#save').click();
  await expect.poll(() => page.evaluate(() => JSON.parse(localStorage.getItem('pb-demo-config')).lights.openRgb)).toEqual({ enabled: true, port: 6800 });
});
