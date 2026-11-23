/**
 * OmniDriver Real Integration & Security Test Suite
 * Imports actual exports from server.js (no local test stubs).
 */

const assert = require('assert');
const os = require('os');
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const {
  detectPhoneMode,
  matchDriverForDevice,
  resolveSafePublicPath,
  sendGA4Telemetry
} = require('./server.js');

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
  assert.strictEqual(trackpadMatches[0].confidence, 100);
  const dfuMatches = matchDriverForDevice({
    name: 'Apple Mobile Device (DFU)',
    primaryHwId: 'USB\\VID_05AC&PID_1227'
  });
  assert.ok(dfuMatches.length >= 1);
  assert.ok(!JSON.stringify(dfuMatches).toLowerCase().includes('exploit'), 'Unsupported exploit claims must be removed');
  console.log(`  ✓ Matched Trackpad (${trackpadMatches[0].driverName}) & verified honest DFU diagnostic labeling.`);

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
  const serverSource = require('fs').readFileSync(path.join(__dirname, 'server.js'), 'utf8');
  assert.ok(!serverSource.includes("os.hostname() + '_' + os.userInfo().username"), 'Must not leak hostname/username PII in client_id');
  console.log('  ✓ Telemetry disabled by default & source contains no host/user PII client ID.');

  console.log('\n====================================================');
  console.log('  All 5 OmniDriver Real Server Tests Passed! [OK]    ');
  console.log('====================================================');
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
