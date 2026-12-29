/**
 * OmniDriver Real Integration & Security Test Suite
 * Imports actual exports from server.js (no local test stubs).
 */

const assert = require('assert');
const http = require('http');
const os = require('os');
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const {
  server,
  detectPhoneMode,
  diffDeviceSnapshots,
  isAllowedLoopbackHost,
  isAllowedLoopbackOrigin,
  isValidDeviceId,
  matchDriverForDevice,
  readStaticPublicFile,
  resolveSafePublicPath,
  sendGA4Telemetry,
  validateMacroRecipePayload
} = require('./server.js');

function httpRequest(port, reqPath, { method = 'GET', headers = {}, body = null } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ hostname: '127.0.0.1', port, path: reqPath, method, headers }, (res) => {
      const chunks = [];
      res.on('data', (c) => chunks.push(c));
      res.on('end', () => {
        resolve({
          status: res.statusCode,
          headers: res.headers,
          body: Buffer.concat(chunks).toString('utf8')
        });
      });
    });
    req.on('error', reject);
    if (body !== null) req.write(body);
    req.end();
  });
}

async function main() {
  console.log('====================================================');
  console.log('  Running OmniDriver Real Server Test Suite         ');
  console.log('====================================================\n');

  // 1. Syntax & Compilation Check
  console.log('[TEST 1] Verifying server.js syntax...');
  execFileSync(process.execPath, ['--check', path.join(__dirname, 'server.js')], { stdio: 'pipe' });
  console.log('  ✓ server.js parsed successfully with zero syntax errors.');

  // 2. Real mobile phone mode classification from server.js
  console.log('\n[TEST 2] Testing mobile phone mode classification (server.js)...');
  const cases = [
    { vid: '05AC', pid: '1281', name: 'Apple Mobile Device', expected: 'Apple Recovery Mode' },
    { vid: '05AC', pid: '1227', name: 'Apple DFU', expected: 'Apple DFU Mode' },
    { vid: '18D1', pid: 'D00D', name: 'Android Fastboot', expected: 'Android Fastboot Mode' },
    { vid: '05C6', pid: '9008', name: 'Qualcomm HS-USB QDLoader 9008', expected: 'Qualcomm 9008 EDL Mode' },
    { vid: '0E8D', pid: '0003', name: 'MTK USB Port', expected: 'MediaTek Preloader / BROM Mode' },
    { vid: '04E8', pid: '685D', name: 'SAMSUNG Mobile USB Modem', expected: 'Samsung Odin / Download Mode' }
  ];
  for (const tc of cases) {
    const res = detectPhoneMode(tc.vid, tc.pid, tc.name);
    assert.strictEqual(res.isPhone, true, `Expected isPhone=true for ${tc.name}`);
    assert.strictEqual(res.mode, tc.expected, `Expected mode ${tc.expected} for ${tc.name}`);
    console.log(`  ✓ Correctly classified ${tc.name} -> [${res.mode}]`);
  }

  // 3. Real Driver Matching Engine from server.js (and honest DFU diagnostic labeling)
  console.log('\n[TEST 3] Testing matchDriverForDevice (server.js)...');
  const trackpadMatches = matchDriverForDevice({
    name: 'Apple Internal Keyboard / Trackpad',
    primaryHwId: 'USB\\VID_05AC&PID_0340&MI_02'
  });
  assert.ok(Array.isArray(trackpadMatches) && trackpadMatches.length >= 1, 'Expected at least 1 match');
  assert.ok(trackpadMatches[0].driverName.includes('AmtPtpDevice.inf'));
  // Hardware-ID evidence is classified; it is never a numeric probability.
  assert.strictEqual(trackpadMatches[0].evidence, 'EXACT_ID_MATCH');
  assert.strictEqual(trackpadMatches[0].confidence, undefined, 'numeric confidence must not be emitted');
  const dfuMatches = matchDriverForDevice({
    name: 'Apple Mobile Device (DFU)',
    primaryHwId: 'USB\\VID_05AC&PID_1227'
  });
  assert.ok(dfuMatches.length >= 1);
  assert.ok(!JSON.stringify(dfuMatches).toLowerCase().includes('exploit'), 'Unsupported exploit claims must be removed');
  // Negative controls (added by the OmniDriver matcher-integrity correction).
  const nameOnly = matchDriverForDevice({ name: 'Generic Touch Pad', primaryHwId: 'USB\\VID_06CB&PID_0001' });
  assert.ok(nameOnly.length >= 1 && nameOnly.every(m => m.evidence !== 'EXACT_ID_MATCH'), 'name-only trackpad must never be exact');
  const wifi = matchDriverForDevice({ name: 'Qualcomm Atheros QCA9377 Wireless Adapter', primaryHwId: 'PCI\\VEN_168C&DEV_0042' });
  assert.ok(wifi.every(m => m.evidence !== 'EXACT_ID_MATCH'), 'unrelated Qualcomm device must not be an exact EDL match');
  const qcEdl = matchDriverForDevice({ name: 'Qualcomm HS-USB QDLoader 9008', primaryHwId: 'USB\\VID_05C6&PID_9008' });
  assert.ok(qcEdl.some(m => m.evidence === 'EXACT_ID_MATCH' && m.driverName.includes('qcser.inf')), 'true EDL ID must remain exact');
  const samsungSsd = matchDriverForDevice({ name: 'Samsung SSD 980 PRO 1TB', primaryHwId: 'SCSI\\DISK&VEN_SAMSUNG' });
  assert.ok(samsungSsd.every(m => m.evidence === 'NAME_HEURISTIC_CANDIDATE'), 'SSD name must be name-only, not exact');
  const appleWrongProduct = matchDriverForDevice({ name: 'Apple Keyboard', primaryHwId: 'USB\\VID_05AC&PID_0250' });
  assert.ok(appleWrongProduct.every(m => m.evidence !== 'EXACT_ID_MATCH'), 'vendor-only Apple ID must not be exact');
  assert.deepStrictEqual(matchDriverForDevice({}), [], 'empty metadata yields no candidates');
  for (const m of [...trackpadMatches, ...nameOnly, ...wifi, ...qcEdl, ...samsungSsd, ...appleWrongProduct]) {
    assert.strictEqual(m.infPath, null, 'no package path may be emitted without verification');
    assert.strictEqual(m.packageVerification.installationAuthorized, false);
    assert.ok(!JSON.stringify(m).includes('C:\\\\'), 'no developer-local absolute path may appear');
  }
  // Canonical ID and interface controls. A product substring is not an exact
  // hardware-ID match; neither is a device-instance ID or a compatible ID.
  const exactCases = [
    ['wrong trackpad interface', {primaryHwId: 'USB\\VID_05AC&PID_0340&MI_01'}, false],
    ['missing required interface', {primaryHwId: 'USB\\VID_05AC&PID_0340'}, false],
    ['long product token', {primaryHwId: 'USB\\VID_05C6&PID_90080'}, false],
    ['prefixed scanner text', {primaryHwId: 'Device USB\\VID_05AC&PID_0340&MI_02'}, false],
    ['unknown bus', {primaryHwId: 'FIXTURE\\VID_05AC&PID_1281'}, false],
    ['instance suffix', {primaryHwId: 'USB\\VID_05C6&PID_9008\\FIXTURE'}, false],
    ['deviceId fallback', {deviceId: 'USB\\VID_05AC&PID_0340&MI_02'}, false],
    ['copied deviceId fallback', {deviceId: 'USB\\VID_05AC&PID_0340&MI_02', primaryHwId: 'USB\\VID_05AC&PID_0340&MI_02', hardwareIds: []}, false],
    ['normalized copied deviceId fallback', {deviceId: 'usb\\vid_05ac&pid_0340&mi_02', primaryHwId: 'USB\\VID_05AC&PID_0340&MI_02', hardwareIds: []}, false],
    ['malformed explicit list', {hardwareIds: 'not an array', primaryHwId: 'USB\\VID_05AC&PID_0340&MI_02'}, false],
    ['compatible-only ID', {compatibleIds: ['USB\\VID_05AC&PID_0340&MI_02']}, false],
    ['noncanonical primary with authoritative list', {primaryHwId: 'USB\\VID_05AC&PID_0340&MI_02', hardwareIds: ['USB\\VID_05AC&PID_0340&MI_01']}, false],
    ['malformed fields', {primaryHwId: 42, hardwareIds: [null, {}, 42], name: 42}, false],
    ['valid lower-case exact trackpad interface', {primaryHwId: 'usb\\vid_05ac&pid_0340&mi_02'}, true],
    ['actual reported ID list', {primaryHwId: 'USB\\VID_05AC&PID_0340&REV_0001&MI_02', hardwareIds: ['USB\\VID_05AC&PID_0340&REV_0001&MI_02', 'USB\\VID_05AC&PID_0340&MI_02']}, true],
    ['valid complete product ID', {primaryHwId: 'USB\\VID_05C6&PID_9008'}, true]
  ];
  for (const [label, dev, expected] of exactCases) {
    const result = matchDriverForDevice({name: 'Synthetic fixture', ...dev});
    assert.strictEqual(result.some(m => m.evidence === 'EXACT_ID_MATCH'), expected, label);
    for (const m of result) {
      assert.strictEqual(m.infPath, null, label);
      assert.strictEqual(m.packageVerification.installationAuthorized, false, label);
    }
  }
  assert.ok(matchDriverForDevice({name: 'Synthetic fixture', primaryHwId: 'USB\\VID_05AC&PID_0340&MI_01'}).some(m => m.evidence === 'VENDOR_FAMILY_CANDIDATE'));
  console.log('  ✓ 16 canonical hardware-ID fixture cases (including interface, bus, identifier boundaries, and observed list).');

  console.log(`  ✓ Matched Trackpad (${trackpadMatches[0].driverName}) & verified honest DFU diagnostic labeling.`);
  console.log('  ✓ Matcher negative controls: name-only, vendor-only, unrelated and empty inputs are never exact; no paths emitted.');

  // 4. Static file path-traversal protection
  console.log('\n[TEST 4] Testing static file path-traversal protection...');
  const tmpRoot = fs.mkdtempSync(path.join(os.tmpdir(), 'omnidriver-static-test-'));
  const pubRoot = path.join(tmpRoot, 'public');
  fs.mkdirSync(pubRoot);
  fs.writeFileSync(path.join(pubRoot, 'index.html'), '<h1>Safe</h1>');
  const outside = path.join(tmpRoot, 'outside.txt');
  fs.writeFileSync(outside, 'PRIVATE_TEST_VALUE');
  try {
    assert.strictEqual(resolveSafePublicPath(pubRoot, '/../../etc/passwd'), null);
    assert.strictEqual(resolveSafePublicPath(pubRoot, '/..%2F..%2Fetc/passwd'), null);
    assert.strictEqual(resolveSafePublicPath(pubRoot, '/%2e%2e/server.js'), null);
    assert.strictEqual(resolveSafePublicPath(pubRoot, '/index.html'), path.resolve(pubRoot, 'index.html'));
    fs.symlinkSync(outside, path.join(pubRoot, 'leak.txt'));
    assert.strictEqual(resolveSafePublicPath(pubRoot, '/leak.txt'), null, 'Symlink to outside file must be rejected');
    const nested = path.join(pubRoot, 'nested');
    fs.mkdirSync(nested);
    fs.symlinkSync(outside, path.join(nested, 'leak.txt'));
    assert.strictEqual(resolveSafePublicPath(pubRoot, '/nested/leak.txt'), null, 'Nested symlink must be rejected');
    assert.strictEqual(resolveSafePublicPath(pubRoot, '/missing.css'), path.join(pubRoot, 'missing.css'), 'Missing files keep ordinary 404 path');
  } finally {
    fs.rmSync(tmpRoot, { recursive: true, force: true });
  }
  console.log('  ✓ Blocked directory traversal vectors and resolved safe public assets.');

  // 5. Telemetry opt-in & PII redaction guard
  console.log('\n[TEST 5] Testing telemetry opt-in & PII guard...');
  const telemetryRes = await sendGA4Telemetry('test_event', { sample: 1 });
  assert.deepStrictEqual(telemetryRes, { skipped: true, reason: 'telemetry_opt_in_disabled' });
  const serverSource = fs.readFileSync(path.join(__dirname, 'server.js'), 'utf8');
  assert.ok(!serverSource.includes("os.hostname() + '_' + os.userInfo().username"), 'Must not leak hostname/username PII in client_id');
  assert.strictEqual(isValidDeviceId('USB\\VID_05AC&PID_0340&MI_02'), true);
  assert.strictEqual(isValidDeviceId('bad"id;rm -rf /'), false);
  console.log('  ✓ Telemetry disabled by default, deviceId validated & no host/user PII client ID.');

  // 6. Live Ephemeral HTTP Server Integration & Adversarial Security Suite
  console.log('\n[TEST 6] Running live ephemeral HTTP integration & security suite...');
  const realPublicDir = path.join(__dirname, 'public');
  const tempSymlinkPath = path.join(realPublicDir, '__test_symlink_escape.html');
  const tempDisallowedPath = path.join(realPublicDir, '__test_secret.pem');
  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  const { port } = server.address();
  try {
    fs.symlinkSync(path.join(__dirname, 'server.js'), tempSymlinkPath);
    fs.writeFileSync(tempDisallowedPath, 'PRIVATE KEY STUB', 'utf8');

    const rootRes = await httpRequest(port, '/');
    assert.strictEqual(rootRes.status, 200);
    assert.strictEqual(rootRes.headers['x-content-type-options'], 'nosniff');
    assert.strictEqual(rootRes.headers['x-frame-options'], 'DENY');
    assert.ok(rootRes.body.includes('<html') || rootRes.body.includes('<!DOCTYPE html'));

    const cssRes = await httpRequest(port, '/style.css');
    assert.strictEqual(cssRes.status, 200);
    assert.ok(cssRes.headers['content-type'].includes('text/css'));

    const notFoundRes = await httpRequest(port, '/nonexistent_asset_67890.html');
    assert.strictEqual(notFoundRes.status, 404);

    const traversal1 = await httpRequest(port, '/../../etc/passwd');
    assert.strictEqual(traversal1.status, 403);
    const traversal2 = await httpRequest(port, '/..%2F..%2Fserver.js');
    assert.strictEqual(traversal2.status, 403);

    const symlinkRes = await httpRequest(port, '/__test_symlink_escape.html');
    assert.strictEqual(symlinkRes.status, 403, 'Live HTTP must reject symlink escape inside public/');

    const disallowedExtRes = await httpRequest(port, '/__test_secret.pem');
    assert.strictEqual(disallowedExtRes.status, 403, 'Live HTTP must reject non-allowlisted file extensions');

    const malformedRes = await httpRequest(port, '/%E0%A4%A');
    assert.ok(malformedRes.status === 400 || malformedRes.status === 403);

    const badMatchRes = await httpRequest(port, '/api/match/%E0%A4%A');
    assert.strictEqual(badMatchRes.status, 400);

    const sysRes = await httpRequest(port, '/api/system');
    assert.strictEqual(sysRes.status, 200);
    assert.strictEqual(sysRes.headers['cache-control'], 'no-store');
    assert.strictEqual(sysRes.headers['x-content-type-options'], 'nosniff');
    const sysJson = JSON.parse(sysRes.body);
    assert.strictEqual(sysJson.username, undefined, '/api/system must not expose local OS username');
    assert.strictEqual(sysJson.hostname, undefined, '/api/system must not expose local hostname');

    const injectUnlatch = await httpRequest(port, '/api/phone/unlatch', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ deviceId: 'USB\\VID_05AC";whoami' })
    });
    assert.strictEqual(injectUnlatch.status, 400);

    const hugePayload = JSON.stringify({ event: 'big', params: { pad: 'A'.repeat(70000) } });
    const hugeRes = await httpRequest(port, '/api/google/telemetry', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'Content-Length': Buffer.byteLength(hugePayload) },
      body: hugePayload
    });
    assert.strictEqual(hugeRes.status, 413);

    // Direct TOCTOU-hardened descriptor check on allowlist
    const directDenied = readStaticPublicFile(realPublicDir, '/__test_secret.pem');
    assert.strictEqual(directDenied.status, 403);

    // 7. NextWave 7.0 Localhost DNS Rebinding, CSRF Origin & CSP/HEAD hardening
    assert.strictEqual(isAllowedLoopbackHost(`127.0.0.1:${port}`), true);
    assert.strictEqual(isAllowedLoopbackHost('evil.example:54321'), false);
    assert.strictEqual(isAllowedLoopbackOrigin(`http://127.0.0.1:${port}`), true);
    assert.strictEqual(isAllowedLoopbackOrigin('https://attacker.example'), false);

    assert.ok((rootRes.headers['content-security-policy'] || '').includes("frame-ancestors 'none'"));

    const headRes = await httpRequest(port, '/', { method: 'HEAD' });
    assert.strictEqual(headRes.status, 200);
    assert.ok(Number(headRes.headers['content-length']) > 0);
    assert.strictEqual(headRes.body.length, 0);

    const dnsRebindRes = await httpRequest(port, '/api/system', {
      headers: { Host: 'evil.example:54321' }
    });
    assert.strictEqual(dnsRebindRes.status, 403, 'DNS rebinding Host header must be rejected');

    const csrfRes = await httpRequest(port, '/api/fix/smart', {
      method: 'POST',
      headers: { Origin: 'https://attacker.example', 'Content-Type': 'application/json' },
      body: '{}'
    });
    assert.strictEqual(csrfRes.status, 403, 'Cross-origin POST CSRF attempt must be rejected');

    const validSameOriginRes = await httpRequest(port, '/api/fix/smart', {
      method: 'POST',
      headers: { Origin: `http://127.0.0.1:${port}`, 'Content-Type': 'application/json' },
      body: '{}'
    });
    // Same-origin requests pass the CSRF guard, but driver installation is disabled: the
    // handler must refuse explicitly (409 install_refused) rather than run pnputil.
    assert.strictEqual(validSameOriginRes.status, 409);
    assert.strictEqual(validSameOriginRes.headers['access-control-allow-origin'], `http://127.0.0.1:${port}`);
    const fixJson = JSON.parse(validSameOriginRes.body);
    assert.strictEqual(fixJson.success, false);
    assert.strictEqual(fixJson.action, 'install_refused');

    // 8. NextWave 10.0 Batch Selection Toolbar, 1-Click Auto Flow Deck & Honest Default Telemetry
    for (const controlId of [
      'btnSelectAll',
      'btnDeselectAll',
      'btnInvertSelection',
      'btnUndoSelection',
      'btnSelectAttention',
      'btnSelectPhones',
      'btnExportSelectedJson',
      'btnOneClickSweep',
      'chkDryRunFlow'
    ]) {
      assert.ok(rootRes.body.includes(controlId), `index.html missing control id=${controlId}`);
    }
    assert.ok(!rootRes.body.includes('Google Cloud Sync: Active'), 'index.html must not hardcode static Google Cloud Sync Active claim');
    assert.ok(rootRes.body.includes('Local Diagnostics Mode'), 'index.html must default to Local Diagnostics Mode');

    const appJsRes = await httpRequest(port, '/app.js');
    assert.strictEqual(appJsRes.status, 200);
    for (const fnName of [
      'batchSelectAll',
      'batchDeselectAll',
      'batchInvertSelection',
      'batchUndoSelection',
      'exportSelectedDevicesJSON',
      'runOneClickDiagnosticsSweep',
      'applyWorkspaceDensity',
      'toggleShortcutLegendModal',
      'computeDeviceSnapshotDiff'
    ]) {
      assert.ok(appJsRes.body.includes(fnName), `app.js missing handler ${fnName}`);
    }

    // 9. NextWave 13.0 Workspace Presets, Shortcut Legend HUD & Snapshot Diff Comparator
    for (const nw13Id of [
      'btnDensityCompact',
      'btnDensityBalanced',
      'btnDensitySpacious',
      'btnToggleFlowDeck',
      'btnSnapshotDiff',
      'btnShortcutLegend',
      'shortcutModal',
      'snapshotDiffBanner'
    ]) {
      assert.ok(rootRes.body.includes(nw13Id), `index.html missing NextWave 13.0 id=${nw13Id}`);
    }

    const diffCheck = diffDeviceSnapshots(
      [
        { id: 'dev-1', name: 'Trackpad', hasError: false, isFallback: false, status: 'OK', driverName: 'AmtPtpDevice.inf' },
        { id: 'dev-2', name: 'RemovedCam', hasError: false, isFallback: true, status: 'WARN', driverName: 'Generic' },
        { id: 'dev-3', name: 'Unchanged', hasError: false, isFallback: false, status: 'OK', driverName: 'HID' }
      ],
      [
        { id: 'dev-1', name: 'Trackpad', hasError: true, isFallback: false, status: 'Code 28', driverName: 'AmtPtpDevice.inf' },
        { id: 'dev-3', name: 'Unchanged', hasError: false, isFallback: false, status: 'OK', driverName: 'HID' },
        { id: 'dev-4', name: 'Android Fastboot', hasError: false, isFallback: false, status: 'OK', driverName: 'WinUSB' }
      ]
    );
    assert.strictEqual(diffCheck.added.length, 1);
    assert.strictEqual(diffCheck.removed.length, 1);
    assert.strictEqual(diffCheck.statusChanged.length, 1);
    assert.strictEqual(diffCheck.unchangedCount, 1);

    // 10. NextWave 17.0 Saved Custom Macro Recipes & validateMacroRecipePayload
    for (const nw17Id of [
      'macroRecipeBar',
      'macroRecipeSelect',
      'btnRunMacroRecipe',
      'btnSaveMacroRecipe',
      'btnExportMacrosJSON',
      'btnImportMacrosJSON',
      'btnDeleteMacroRecipe',
      'macroImportFileInput'
    ]) {
      assert.ok(rootRes.body.includes(nw17Id), `index.html missing NextWave 17.0 id=${nw17Id}`);
    }
    for (const nw17Fn of [
      'loadSavedMacroRecipes',
      'saveCurrentMacroRecipe',
      'runSelectedMacroRecipe',
      'exportMacroRecipesJSON',
      'importMacroRecipesJSON',
      'deleteSelectedMacroRecipe'
    ]) {
      assert.ok(appJsRes.body.includes(nw17Fn), `app.js missing NextWave 17.0 handler ${nw17Fn}`);
    }

    const validSingle = validateMacroRecipePayload({
      id: 'm1',
      name: 'Quick Attention Audit',
      steps: ['rescan', 'attention_filter', 'snapshot_diff'],
      dryRun: true
    });
    assert.strictEqual(validSingle.valid, true);
    assert.strictEqual(validSingle.recipes.length, 1);
    assert.strictEqual(validSingle.recipes[0].dryRun, true);

    const validBatch = validateMacroRecipePayload([
      { name: 'Full Sweep', steps: ['rescan', 'export_selected'] }
    ]);
    assert.strictEqual(validBatch.valid, true);
    assert.strictEqual(validBatch.recipes.length, 1);

    assert.strictEqual(validateMacroRecipePayload(null).valid, false);
    assert.strictEqual(validateMacroRecipePayload([]).valid, false);
    assert.strictEqual(validateMacroRecipePayload({ name: '   ', steps: ['rescan'] }).valid, false);
    assert.strictEqual(validateMacroRecipePayload({ name: 'BadStep', steps: ['rescan', 'rm_rf'] }).valid, false);
    assert.strictEqual(validateMacroRecipePayload({ name: 'TooMany', steps: Array(9).fill('rescan') }).valid, false);
    assert.strictEqual(validateMacroRecipePayload({ name: 'BadDry', steps: ['rescan'], dryRun: 'yes' }).valid, false);

    // Honest-claims guard: UI must not advertise exploit/bypass/FRP capability.
    for (const [label, body] of [['index.html', rootRes.body], ['app.js', appJsRes.body]]) {
      assert.ok(!/checkm8|gaster|(?<![_a-z])pwndfu(?![a-z_])|exploit bypass|\bFRP\b/i.test(body), `${label} advertises exploit/bypass/FRP capability`);
    }
    const bad = await httpRequest(port, '/api/phone/route', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{"mode":"../../evil"}' });
    // Installation is disabled, so the route refuses explicitly before reading the mode.
    assert.strictEqual(bad.status, 409, 'route must refuse explicitly, not crash');
    assert.strictEqual(JSON.parse(bad.body).action, 'install_refused');
    assert.ok(!/"success":\s*true/.test(bad.body), 'unknown route mode must not report success');

    console.log(`  ✓ Live HTTP server (127.0.0.1:${port}) passed 48 endpoint/static/CSRF/CSP/GUI/Macro contract checks.`);
  } finally {
    try { fs.unlinkSync(tempSymlinkPath); } catch (e) {}
    try { fs.unlinkSync(tempDisallowedPath); } catch (e) {}
    await new Promise((resolve) => server.close(resolve));
  }

  console.log('\n====================================================');
  console.log('  All 6 OmniDriver Real Server Tests Passed! [OK]    ');
  console.log('====================================================');
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
