import test, { mock } from 'node:test';
import assert from 'node:assert/strict';
import { pathToFileURL } from 'node:url';
import path from 'node:path';
import { installWorld, createDotNetRef, mapsRoot } from '../support/harness.mjs';

// The Google loader on a phone with a weak connection: the script request fails, is tried again, and a failure is not kept for the
// life of the page. The SDK itself is a stand-in that stops createMap right after loading, which is all these tests look at.
const world = await installWorld();
// Each test gets its own copy of the module, so what one test's loader remembered never reaches the next.
let googleInterop;
let copy = 0;
const options = { elementId: 'google-map', apiKey: 'test-key', latitude: 0, longitude: 0, zoom: 2 };
const loaded = 'loaded past the script';

const flush = () => new Promise(resolve => setImmediate(resolve));
const scripts = () => world.documentHead.children.filter(child => child.tagName === 'SCRIPT');
const callbackOf = script => new URL(script.src).searchParams.get('callback');

function answerWithSdk(script) {
    globalThis.google = { maps: { importLibrary: async () => ({}), Map: class { constructor() { throw new Error(loaded); } } } };
    globalThis[callbackOf(script)]();
}

test.beforeEach(async () => {
    googleInterop = await import(`${pathToFileURL(path.join(mapsRoot, 'googleMapInterop.js')).href}?copy=${++copy}`);
    delete globalThis.google;
    world.documentHead.children.length = 0;
    mock.timers.enable({ apis: ['setTimeout'] });
});

test.afterEach(() => mock.timers.reset());

test('a script that cannot be fetched is tried twice more, then fails the map with a message that names the API', async () => {
    const pending = googleInterop.createMap(createDotNetRef(), options);
    pending.catch(() => { });

    for (const delay of [1500, 4000]) {
        await flush();
        assert.equal(scripts().length, 1, 'only the attempt in progress is in the page');
        scripts()[0].onerror();
        await flush();
        assert.equal(scripts().length, 0, 'a failed script is taken out of the page');
        mock.timers.tick(delay);
    }

    await flush();
    scripts()[0].onerror();

    await assert.rejects(pending, /Google Maps JavaScript API could not be loaded/);
    assert.equal(scripts().length, 0);
});

test('a retry that reaches Google carries on with the map', async () => {
    const pending = googleInterop.createMap(createDotNetRef(), options);

    await flush();
    scripts()[0].onerror();
    await flush();
    mock.timers.tick(1500);
    await flush();

    answerWithSdk(scripts()[0]);

    await assert.rejects(pending, new RegExp(loaded));
});

test('after the map gave up, the next attempt loads the script again instead of reusing the failure', async () => {
    const failed = googleInterop.createMap(createDotNetRef(), options);
    failed.catch(() => { });

    for (const delay of [1500, 4000, 0]) {
        await flush();
        scripts()[0].onerror();
        await flush();
        mock.timers.tick(delay);
    }
    await assert.rejects(failed, /could not be loaded/);

    const retried = googleInterop.createMap(createDotNetRef(), options);
    await flush();
    assert.equal(scripts().length, 1, 'the second attempt adds a new script');

    answerWithSdk(scripts()[0]);

    await assert.rejects(retried, new RegExp(loaded));
});
