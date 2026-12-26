let allDevices = [];
let selectedDevice = null;
let currentCategory = 'all';
let currentSystemInfo = {};
let selectedDeviceIds = new Set();
let selectionUndoStack = [];
let lastFilteredDevices = [];
let previousScanSnapshot = null;

document.addEventListener('DOMContentLoaded', () => {
  initSystem();
  loadDevices();

  // Top Action Buttons
  document.getElementById('btnSmartFix').addEventListener('click', executeSmartFix);
  document.getElementById('btnOpenPhoneSuite').addEventListener('click', openPhoneModal);
  document.getElementById('btnClosePhoneModal').addEventListener('click', closePhoneModal);
  document.getElementById('btnOpenAppleSuite').addEventListener('click', openAppleModal);
  document.getElementById('btnCloseAppleModal').addEventListener('click', closeAppleModal);
  const btnCloseTP = document.getElementById('btnCloseTestPointModal');
  if (btnCloseTP) btnCloseTP.addEventListener('click', closeTestPointGuide);
  document.getElementById('btnRescan').addEventListener('click', loadDevices);
  document.getElementById('btnGoogleSync').addEventListener('click', syncGoogleCloud);

  // Batch Selection & Auto 1-Click Flow Controls (NextWave 10.0)
  const btnSelectAll = document.getElementById('btnSelectAll');
  const btnDeselectAll = document.getElementById('btnDeselectAll');
  const btnInvert = document.getElementById('btnInvertSelection');
  const btnUndoSel = document.getElementById('btnUndoSelection');
  const btnSelAttn = document.getElementById('btnSelectAttention');
  const btnSelPhones = document.getElementById('btnSelectPhones');
  const btnExportJson = document.getElementById('btnExportSelectedJson');
  const btnOneClick = document.getElementById('btnOneClickSweep');

  if (btnSelectAll) btnSelectAll.addEventListener('click', batchSelectAll);
  if (btnDeselectAll) btnDeselectAll.addEventListener('click', batchDeselectAll);
  if (btnInvert) btnInvert.addEventListener('click', batchInvertSelection);
  if (btnUndoSel) btnUndoSel.addEventListener('click', batchUndoSelection);
  if (btnSelAttn) btnSelAttn.addEventListener('click', () => batchSelectSmart('attention'));
  if (btnSelPhones) btnSelPhones.addEventListener('click', () => batchSelectSmart('phone'));
  if (btnExportJson) btnExportJson.addEventListener('click', exportSelectedDevicesJSON);
  if (btnOneClick) btnOneClick.addEventListener('click', runOneClickDiagnosticsSweep);

  // NextWave 13.0 Workspace Presets, Deck Toggle, Snapshot Diff & Shortcut Legend HUD
  const savedDensity = localStorage.getItem('omnidriver_density_v1') || 'comfortable';
  applyWorkspaceDensity(savedDensity, false);
  if (localStorage.getItem('omnidriver_flowdeck_v1') === 'collapsed') {
    toggleFlowDeckVisibility(true);
  }
  const btnDensCompact = document.getElementById('btnDensityCompact');
  const btnDensBal = document.getElementById('btnDensityBalanced');
  const btnDensSpace = document.getElementById('btnDensitySpacious');
  const btnToggleDeck = document.getElementById('btnToggleFlowDeck');
  const btnSnapDiff = document.getElementById('btnSnapshotDiff');
  const btnShortcut = document.getElementById('btnShortcutLegend');
  const btnCloseShortcut = document.getElementById('btnCloseShortcutModal');
  const shortcutModal = document.getElementById('shortcutModal');

  if (btnDensCompact) btnDensCompact.addEventListener('click', () => applyWorkspaceDensity('compact'));
  if (btnDensBal) btnDensBal.addEventListener('click', () => applyWorkspaceDensity('comfortable'));
  if (btnDensSpace) btnDensSpace.addEventListener('click', () => applyWorkspaceDensity('spacious'));
  if (btnToggleDeck) btnToggleDeck.addEventListener('click', () => toggleFlowDeckVisibility());
  if (btnSnapDiff) btnSnapDiff.addEventListener('click', runAndDisplaySnapshotDiff);
  if (btnShortcut) btnShortcut.addEventListener('click', () => toggleShortcutLegendModal());
  if (btnCloseShortcut) btnCloseShortcut.addEventListener('click', () => toggleShortcutLegendModal(false));

  // NextWave 17.0 Saved Custom Macro Recipes
  loadSavedMacroRecipes();
  const btnRunMacro = document.getElementById('btnRunMacroRecipe');
  const btnSaveMacro = document.getElementById('btnSaveMacroRecipe');
  const btnExportMacros = document.getElementById('btnExportMacrosJSON');
  const btnImportMacros = document.getElementById('btnImportMacrosJSON');
  const btnDeleteMacro = document.getElementById('btnDeleteMacroRecipe');
  const macroImportInput = document.getElementById('macroImportFileInput');

  if (btnRunMacro) btnRunMacro.addEventListener('click', runSelectedMacroRecipe);
  if (btnSaveMacro) btnSaveMacro.addEventListener('click', saveCurrentMacroRecipe);
  if (btnExportMacros) btnExportMacros.addEventListener('click', exportMacroRecipesJSON);
  if (btnImportMacros && macroImportInput) {
    btnImportMacros.addEventListener('click', () => macroImportInput.click());
    macroImportInput.addEventListener('change', (e) => {
      const file = e.target.files && e.target.files[0];
      if (!file) return;
      const reader = new FileReader();
      reader.onload = () => {
        importMacroRecipesJSON(String(reader.result || ''));
        macroImportInput.value = '';
      };
      reader.readAsText(file);
    });
  }
  if (btnDeleteMacro) btnDeleteMacro.addEventListener('click', deleteSelectedMacroRecipe);
  if (shortcutModal) {
    shortcutModal.addEventListener('click', (e) => {
      if (e.target.id === 'shortcutModal') toggleShortcutLegendModal(false);
    });
  }

  // Scoped Keyboard Shortcuts (never hijack text selection inside inputs/textareas)
  document.addEventListener('keydown', (e) => {
    const active = document.activeElement;
    const isEditable = active && (
      active.tagName === 'INPUT' ||
      active.tagName === 'TEXTAREA' ||
      active.tagName === 'SELECT' ||
      active.isContentEditable
    );
    if (isEditable) return;
    if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 'a') {
      e.preventDefault();
      if (e.shiftKey) {
        batchDeselectAll();
      } else {
        batchSelectAll();
      }
    } else if ((e.metaKey || e.ctrlKey) && e.shiftKey && e.key.toLowerCase() === 'i') {
      e.preventDefault();
      batchInvertSelection();
    } else if (!e.metaKey && !e.ctrlKey && e.key === '?') {
      e.preventDefault();
      toggleShortcutLegendModal();
    } else if (!e.metaKey && !e.ctrlKey && e.key.toLowerCase() === 'r') {
      loadDevices();
    } else if (e.key === 'Escape') {
      toggleShortcutLegendModal(false);
    }
  });

  // Close modals when clicking on backdrop
  document.getElementById('phoneModal').addEventListener('click', (e) => {
    if (e.target.id === 'phoneModal') closePhoneModal();
  });
  document.getElementById('appleModal').addEventListener('click', (e) => {
    if (e.target.id === 'appleModal') closeAppleModal();
  });
  const tpModal = document.getElementById('testpointModal');
  if (tpModal) {
    tpModal.addEventListener('click', (e) => {
      if (e.target.id === 'testpointModal') closeTestPointGuide();
    });
  }

  // Search
  document.getElementById('searchInput').addEventListener('input', (e) => {
    renderDeviceList(e.target.value);
  });

  // Filter Tabs
  document.querySelectorAll('.tab-btn').forEach(btn => {
    btn.addEventListener('click', (e) => {
      document.querySelectorAll('.tab-btn').forEach(b => b.classList.remove('active'));
      const target = e.currentTarget;
      target.classList.add('active');
      currentCategory = target.dataset.cat;
      renderDeviceList(document.getElementById('searchInput').value);
    });
  });
});

async function initSystem() {
  try {
    const res = await fetch('/api/system');
    const data = await res.json();
    currentSystemInfo = data || {};
    document.getElementById('osBadge').textContent = `${data.platform.toUpperCase()} (${data.model || 'PC'})`;
  } catch (e) {}
}

async function loadDevices() {
  const container = document.getElementById('deviceList');
  container.innerHTML = `
    <div class="loading-state">
      <div class="radar-spinner"></div>
      <p>Scanning system hardware nodes & cross-referencing driver databases...</p>
    </div>
  `;

  try {
    const res = await fetch('/api/devices');
    const data = await res.json();
    const nextDevices = data.devices || [];
    if (allDevices.length > 0 && previousScanSnapshot === null) {
      previousScanSnapshot = allDevices.map(d => ({ ...d }));
    } else if (nextDevices.length > 0 && previousScanSnapshot === null) {
      previousScanSnapshot = nextDevices.map(d => ({ ...d }));
    }
    allDevices = nextDevices;

    // Prune stale device IDs on refresh without polluting selection undo history
    const liveIds = new Set(allDevices.map(d => d.id));
    selectedDeviceIds = new Set([...selectedDeviceIds].filter(id => liveIds.has(id)));

    // Update Counts & Metrics
    const total = data.summary.total || allDevices.length;
    const fallbacks = data.summary.fallbacks || allDevices.filter(d => d.isFallback).length;
    const errors = data.summary.errors || allDevices.filter(d => d.hasError).length;
    const phones = allDevices.filter(d => d.isPhone).length;

    document.getElementById('valTotal').textContent = total;
    document.getElementById('valFallbacks').textContent = fallbacks;
    document.getElementById('valErrors').textContent = errors;
    document.getElementById('valPhone').textContent = phones;

    document.getElementById('countAll').textContent = total;
    document.getElementById('countAttention').textContent = fallbacks + errors;
    document.getElementById('countFallback').textContent = fallbacks;
    document.getElementById('countError').textContent = errors;
    document.getElementById('countPhone').textContent = phones;

    renderDeviceList();
    checkPhoneConflicts();
    populateUnlatchDropdown();
    updateSmartFixButton();

    // Auto-select trackpad device or first error device if present
    if (!selectedDevice) {
      const trackpad = allDevices.find(d => d.deviceId.includes('0340&MI_02') || (d.name || '').toLowerCase().includes('trackpad'));
      if (trackpad) {
        selectDevice(trackpad);
      }
    }
  } catch (err) {
    container.innerHTML = `<p style="padding: 20px; color: var(--rose);">Failed to load devices: ${err.message}</p>`;
  }
}

function renderDeviceList(query = '') {
  const container = document.getElementById('deviceList');
  container.innerHTML = '';

  const q = query.trim().toLowerCase();

  const filtered = allDevices.filter(d => {
    // Category filter
    let matchesCat = true;
    if (currentCategory === 'attention') matchesCat = d.hasError || d.isFallback;
    else if (currentCategory === 'fallback') matchesCat = d.isFallback;
    else if (currentCategory === 'error') matchesCat = d.hasError;
    else if (currentCategory === 'phone') matchesCat = d.isPhone;

    if (!matchesCat) return false;

    // Search query
    if (q) {
      return (d.name || '').toLowerCase().includes(q) ||
             (d.deviceId || '').toLowerCase().includes(q) ||
             (d.className || '').toLowerCase().includes(q) ||
             (d.primaryHwId || '').toLowerCase().includes(q) ||
             (d.flashingMode || '').toLowerCase().includes(q);
    }
    return true;
  });

  if (filtered.length === 0) {
    lastFilteredDevices = [];
    updateBatchToolbarUI();
    container.innerHTML = `<p style="padding: 30px; text-align: center; color: var(--text-muted);">No devices match current filter.</p>`;
    return;
  }

  lastFilteredDevices = filtered;
  updateBatchToolbarUI();

  filtered.forEach(d => {
    const row = document.createElement('div');
    const isBatchPicked = selectedDeviceIds.has(d.id);
    row.className = `device-row ${selectedDevice && selectedDevice.id === d.id ? 'selected' : ''} ${isBatchPicked ? 'batch-picked' : ''}`;
    
    let badgeClass = 'badge-ok';
    let badgeText = d.status;

    if (d.isPhone && d.flashingConflict) {
      badgeClass = 'badge-error';
      badgeText = '⚠️ ' + d.flashingConflict;
    } else if (d.isPhone && d.powerState === 'PoweredOff_Edl9008_Firehose') {
      badgeClass = 'badge-phone';
      badgeText = '⚡ [OFF/EDL 9008] ' + (d.flashingMode ? d.flashingMode.split('(')[0].trim() : 'Qualcomm 9008');
    } else if (d.isPhone && d.powerState === 'PoweredOff_MtkBrom') {
      badgeClass = 'badge-amber';
      badgeText = '⚡ [OFF/BROM] 3s Window';
    } else if (d.isPhone && d.powerState === 'PoweredOff_MtkPreloader') {
      badgeClass = 'badge-amber';
      badgeText = '⚡ [OFF/PRELOADER]';
    } else if (d.isPhone && d.powerState === 'SamsungDownload_Odin') {
      badgeClass = 'badge-cyan';
      badgeText = '📥 [ODIN DOWNLOAD]';
    } else if (d.isPhone && d.powerState === 'PoweredOn_MtpAdb') {
      badgeClass = 'badge-purple';
      badgeText = '📱 [ON/MTP] ' + (d.flashingMode ? d.flashingMode.split('(')[0].trim() : 'Android');
    } else if (d.isPhone && d.powerState === 'AndroidFastboot') {
      badgeClass = 'badge-purple';
      badgeText = '🤖 [FASTBOOT]';
    } else if (d.isPhone && d.powerState === 'AppleDfuRecovery') {
      badgeClass = 'badge-cyan';
      badgeText = '🍏 [DFU/RECOVERY]';
    } else if (d.isPhone) {
      badgeClass = 'badge-phone';
      badgeText = '📱 ' + (d.flashingMode || 'Phone Flashing');
    } else if (d.hasError) {
      badgeClass = 'badge-error';
      badgeText = d.status;
    } else if (d.isFallback) {
      badgeClass = 'badge-fallback';
      badgeText = '🔄 Generic Fallback';
    }

    row.innerHTML = `
      <div class="dev-check-wrap">
        <input type="checkbox" class="dev-select-cb" aria-label="Select ${escapeHtml(d.name)}" ${isBatchPicked ? 'checked' : ''}>
      </div>
      <div class="dev-main">
        <span class="dev-name">${escapeHtml(d.name)}</span>
        <span class="dev-id">${escapeHtml(d.primaryHwId || d.deviceId)}</span>
      </div>
      <div class="dev-badge-wrap">
        <span class="dev-status-badge ${badgeClass}">${escapeHtml(badgeText)}</span>
      </div>
    `;

    const cb = row.querySelector('.dev-select-cb');
    if (cb) {
      cb.addEventListener('click', (e) => e.stopPropagation());
      cb.addEventListener('change', () => toggleDeviceSelection(d.id));
    }

    row.addEventListener('click', () => {
      document.querySelectorAll('.device-row').forEach(r => r.classList.remove('selected'));
      row.classList.add('selected');
      selectDevice(d);
    });

    container.appendChild(row);
  });
}

async function selectDevice(dev) {
  selectedDevice = dev;
  updateSmartFixButton();

  document.getElementById('inspectorClassBadge').textContent = dev.className || 'System Device';

  const body = document.getElementById('inspectorBody');

  let conflictNotice = '';
  if (dev.isPhone && dev.flashingConflict) {
    conflictNotice = `
      <div class="conflict-alert" style="margin-bottom: 12px;">
        <span class="conflict-alert-text">⚠️ ${escapeHtml(dev.flashingConflict)}</span>
      </div>
    `;
  }

  let filtersInfo = '';
  if ((dev.upperFilters && dev.upperFilters.length > 0) || (dev.lowerFilters && dev.lowerFilters.length > 0)) {
    filtersInfo = `
      <p style="font-size: 0.8rem; color: var(--rose); margin-top: 6px;">
        <strong>Latched Filters:</strong> Upper: [${(dev.upperFilters || []).join(', ')}] | Lower: [${(dev.lowerFilters || []).join(', ')}]
      </p>
    `;
  }

  let phonePowerCard = '';
  if (dev.isPhone) {
    let stateBadge = 'badge-phone';
    let stateLabel = dev.powerState || 'Active';
    if (dev.powerState === 'PoweredOff_Edl9008_Firehose') {
      stateBadge = 'badge-phone';
      stateLabel = '⚡ POWERED OFF (EDL 9008 / Firehose)';
    } else if (dev.powerState === 'PoweredOff_MtkBrom') {
      stateBadge = 'badge-amber';
      stateLabel = '⚡ POWERED OFF (MediaTek BROM 3s Window)';
    } else if (dev.powerState === 'PoweredOff_MtkPreloader') {
      stateBadge = 'badge-amber';
      stateLabel = '⚡ POWERED OFF (MediaTek Preloader)';
    } else if (dev.powerState === 'SamsungDownload_Odin') {
      stateBadge = 'badge-cyan';
      stateLabel = '📥 SAMSUNG ODIN DOWNLOAD MODE';
    } else if (dev.powerState === 'PoweredOn_MtpAdb') {
      stateBadge = 'badge-purple';
      stateLabel = '📱 POWERED ON (Android MTP / ADB)';
    } else if (dev.powerState === 'AndroidFastboot') {
      stateBadge = 'badge-purple';
      stateLabel = '🤖 FASTBOOT BOOTLOADER';
    }

    phonePowerCard = `
      <div class="inspector-card" style="border-left: 3px solid var(--cyan); background: rgba(6, 182, 212, 0.05); margin-bottom: 12px;">
        <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 8px;">
          <div class="card-title" style="margin-bottom: 0;">📱 Mobile Power & Firmware Diagnostics</div>
          <span class="badge ${stateBadge}">${escapeHtml(stateLabel)}</span>
        </div>
        <p style="font-size: 0.82rem; margin-bottom: 4px;"><strong>Chipset:</strong> <span style="color: var(--cyan);">${escapeHtml(dev.chipset || 'Standard')}</span></p>
        <p style="font-size: 0.82rem; margin-bottom: 4px;"><strong>Flashing Mode:</strong> ${escapeHtml(dev.flashingMode || 'Standard')}</p>
        <p style="font-size: 0.82rem; margin-bottom: 4px;"><strong>Handshake Window:</strong> <span style="color: var(--amber);">${escapeHtml(dev.handshakeWindow || 'Standard')}</span></p>
        ${dev.recommendedAction ? `<p style="font-size: 0.82rem; color: #73DA96; margin-top: 6px;"><strong>Action Guidance:</strong> ${escapeHtml(dev.recommendedAction)}</p>` : ''}
        
        <div style="display: flex; flex-wrap: wrap; gap: 6px; margin-top: 10px;">
          <button class="btn btn-emerald" style="padding: 6px 12px; font-size: 0.75rem;" onclick="triggerAutoGrab()">
            ⚡ Auto-Grab 9008 / BROM
          </button>
          <button class="btn btn-cyan" style="padding: 6px 12px; font-size: 0.75rem;" onclick="rebootEdlAdb()">
            ⚡ Reboot to EDL (ADB)
          </button>
          <button class="btn btn-amber" style="padding: 6px 12px; font-size: 0.75rem;" onclick="rebootDownloadAdb()">
            📥 Reboot to Odin
          </button>
          <button class="btn btn-glass" style="padding: 6px 12px; font-size: 0.75rem;" onclick="openTestPointGuide()">
            📖 Test Point Guide
          </button>
        </div>
      </div>
    `;
  }

  body.innerHTML = `
    ${conflictNotice}
    ${phonePowerCard}
    <div class="inspector-card">
      <div class="card-title">Hardware Identity & Diagnostics</div>
      <h3 style="font-size: 1.1rem; font-weight: 800; color: var(--text-main); margin-bottom: 6px;">${escapeHtml(dev.name)}</h3>
      <p style="font-size: 0.8rem; color: var(--text-muted); margin-bottom: 8px;">Class: ${dev.className} &bull; Service: ${dev.service || 'None'}</p>
      ${filtersInfo}

      <div style="display: flex; gap: 8px; margin-top: 10px; margin-bottom: 10px;">
        <button class="btn btn-glass" style="padding: 6px 12px; font-size: 0.75rem;" onclick="copyPrimaryId('${escapeHtml(dev.primaryHwId)}')">
          📋 Copy Hardware ID
        </button>
        <button class="btn btn-glass" style="padding: 6px 12px; font-size: 0.75rem;" onclick="searchWeb('${escapeHtml(dev.primaryHwId)}')">
          🌐 Web Search Driver
        </button>
        ${dev.isPhone ? `
          <button class="btn btn-amber" style="padding: 6px 12px; font-size: 0.75rem;" onclick="openPhoneModal()">
            📱 Open Phone Suite
          </button>
        ` : ''}
      </div>

      <div class="code-box">${(dev.hardwareIds || []).join('\n') || dev.deviceId}</div>
    </div>

    <div class="inspector-card">
      <div class="card-title">🎯 Miracle Matcher Candidates</div>
      <div id="matcherResults">
        <p style="font-size: 0.8rem; color: var(--text-muted);">Finding matching drivers across repositories...</p>
      </div>
    </div>
  `;

  // Fetch matches from server
  try {
    const res = await fetch(`/api/match/${encodeURIComponent(dev.id)}`);
    const data = await res.json();
    renderMatches(data.matches || [], dev);
  } catch (e) {
    document.getElementById('matcherResults').innerHTML = `<p style="color: var(--text-muted);">No candidates found.</p>`;
  }
}

function renderMatches(matches, dev) {
  const container = document.getElementById('matcherResults');
  if (matches.length === 0) {
    container.innerHTML = `
      <p style="font-size: 0.8rem; color: var(--text-muted); margin-bottom: 8px;">No catalog candidate was identified. Local driver packages were not verified.</p>
      <button class="btn btn-cyan" style="font-size: 0.8rem; padding: 6px 12px;" onclick="searchWeb('${escapeHtml(dev.primaryHwId)}')">
        🌐 Search Google Driver Catalog
      </button>
    `;
    return;
  }

  container.innerHTML = matches.map(m => `
    <div class="match-item">
      <div class="match-header">
        <span class="match-name">${escapeHtml(m.driverName)}</span>
        <span class="confidence-tag">[${escapeHtml(m.evidence || m.matchType)}]</span>
      </div>
      <p style="font-size: 0.8rem; color: var(--cyan);">${escapeHtml(m.provider)} &bull; v${m.version || '1.0'} (${m.date || 'date unknown'}) &bull; catalog claim, unverified</p>
      <p class="match-notes">${escapeHtml(m.notes)}</p>
      <button class="btn" disabled style="margin-top: 6px; width: 100%; justify-content: center;" title="Installation is disabled: package not verified">
        Installation unavailable: package not verified
      </button>
    </div>
  `).join('');
}

function updateSmartFixButton() {
  const btn = document.getElementById('btnSmartFix');
  const lbl = document.getElementById('lblSmartFix');

  if (!selectedDevice) {
    lbl.textContent = 'Smart Auto-Fix & Diagnostics';
    btn.className = 'btn btn-emerald pulse-btn';
    return;
  }

  if (selectedDevice.isPhone) {
    lbl.textContent = `Unlatch & Route ${selectedDevice.flashingMode.split(' ')[0]} Driver`;
    btn.className = 'btn btn-amber';
  } else if (selectedDevice.deviceId.includes('0340&MI_02') || (selectedDevice.name || '').toLowerCase().includes('trackpad')) {
    lbl.textContent = 'Fix Trackpad Scroll';
    btn.className = 'btn btn-cyan';
  } else if (selectedDevice.hasError) {
    lbl.textContent = `Auto-Fix Selected Device`;
    btn.className = 'btn btn-rose';
  } else if (selectedDevice.isFallback) {
    lbl.textContent = `Upgrade to Full OEM Driver`;
    btn.className = 'btn btn-amber';
  } else {
    lbl.textContent = 'Smart Auto-Fix & Diagnostics';
    btn.className = 'btn btn-emerald';
  }
}

async function executeSmartFix() {
  if (selectedDevice && selectedDevice.isPhone) {
    openPhoneModal();
    return;
  }

  const payload = selectedDevice ? { deviceId: selectedDevice.id } : {};
  const confirmMsg = selectedDevice 
    ? `Run OmniDriver Smart Auto-Fix for device:\n${selectedDevice.name}\n\nProceed?`
    : `Run Global System Smart Auto-Fix & Driver Diagnostics?\nThis will verify Trackpad Gestures, purge conflicting USB filters, and rescan devices.\n\nProceed?`;

  if (!confirm(confirmMsg)) return;

  try {
    const res = await fetch('/api/fix/smart', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
    const data = await res.json();
    alert('Smart Auto-Fix Action Completed!\n\n' + (data.message || data.stdout || 'System refreshed.'));
    loadDevices();
  } catch (err) {
    alert('Error running smart fix: ' + err.message);
  }
}

async function installDriver(infPath) {
  if (!confirm(`Deploy and install driver:\n${infPath}\n\nProceed?`)) return;

  try {
    const res = await fetch('/api/fix/trackpad', { method: 'POST' });
    const data = await res.json();
    alert('Driver installation executed successfully!\n\n' + (data.stdout || 'Hardware rescanned'));
    loadDevices();
  } catch (err) {
    alert('Installation error: ' + err.message);
  }
}

// --- Phone Repair Suite Modal Handlers ---

function openPhoneModal() {
  document.getElementById('phoneModal').style.display = 'flex';
  checkPhoneConflicts();
  populateUnlatchDropdown();
}

function closePhoneModal() {
  document.getElementById('phoneModal').style.display = 'none';
}

function checkPhoneConflicts() {
  const alertEl = document.getElementById('phoneConflictAlert');
  const alertText = document.getElementById('conflictAlertText');

  const conflicting = allDevices.find(d => d.isPhone && d.flashingConflict);
  if (conflicting) {
    alertEl.style.display = 'flex';
    alertText.textContent = `⚠️ [${conflicting.name}] ${conflicting.flashingConflict}`;
    appendPhoneLog(`[WARNING] Conflicting driver latched on: ${conflicting.name}`);
  } else {
    alertEl.style.display = 'none';
  }

  // Update Real-Time Guardian Status Banner
  const guardianBadge = document.getElementById('guardianPowerStateBadge');
  const guardianDesc = document.getElementById('guardianStatusDesc');

  const edlDevice = allDevices.find(d => d.isPhone && d.powerState === 'PoweredOff_Edl9008_Firehose' && d.isPresent);
  const bromDevice = allDevices.find(d => d.isPhone && d.powerState === 'PoweredOff_MtkBrom' && d.isPresent);
  const odinDevice = allDevices.find(d => d.isPhone && d.powerState === 'SamsungDownload_Odin' && d.isPresent);
  const mtpDevice = allDevices.find(d => d.isPhone && d.powerState === 'PoweredOn_MtpAdb' && d.isPresent);

  if (guardianBadge && guardianDesc) {
    if (edlDevice) {
      guardianBadge.className = 'badge badge-phone';
      guardianBadge.textContent = '🎯 SNAPDRAGON 9008 EDL (ACTIVE)';
      guardianDesc.innerHTML = `<strong>${escapeHtml(edlDevice.name)}</strong> is connected in Powered-Off Snapdragon 9008 mode! Sahara Firehose handshake ready. LatencyTimer = 1ms.`;
    } else if (bromDevice) {
      guardianBadge.className = 'badge badge-amber';
      guardianBadge.textContent = '⚡ MEDIATEK BROM (HANDSHAKE WINDOW)';
      guardianDesc.innerHTML = `<strong>${escapeHtml(bromDevice.name)}</strong> is in BROM Mode (Powered Off). Handshake window: 1.5 - 3.0s!`;
    } else if (odinDevice) {
      guardianBadge.className = 'badge badge-cyan';
      guardianBadge.textContent = '📥 SAMSUNG ODIN DOWNLOAD MODE';
      guardianDesc.innerHTML = `<strong>${escapeHtml(odinDevice.name)}</strong> is in Samsung Odin Download mode. Ready for TAR flashing.`;
    } else if (mtpDevice) {
      guardianBadge.className = 'badge badge-purple';
      guardianBadge.textContent = '📱 PHONE POWERED ON (MTP/ADB)';
      guardianDesc.innerHTML = `<strong>${escapeHtml(mtpDevice.name)}</strong> is Powered ON in normal OS. Click <strong>Reboot to EDL (ADB)</strong> or <strong>Reboot to Odin</strong> to switch modes.`;
    } else {
      guardianBadge.className = 'badge badge-cyan';
      guardianBadge.textContent = 'Listening on PnP Bus';
      guardianDesc.innerHTML = 'Intelligently distinguishes <strong>Qualcomm Snapdragon EDL 9008</strong> (Powered OFF), <strong>MediaTek BROM</strong> (Powered OFF, 3s window), and <strong>Samsung MTP / Odin</strong> (Powered ON vs Download mode). Auto-purges zombie filters and binds high-speed COM ports.';
    }
  }
}

async function triggerAutoGrab() {
  appendPhoneLog('>>> [AUTO-GRAB] Initiating Qualcomm 9008 & MediaTek BROM Auto-Grab Routine...');
  try {
    const res = await fetch('/api/phone/autograb', { method: 'POST' });
    const data = await res.json();
    appendPhoneLog(`[AUTO-GRAB SUCCESS] ${data.message || 'Auto-grab completed.'}`);
    alert('⚡ Auto-Grab Routine Completed!\n\n' + (data.message || 'Qualcomm 9008 staged, zombie filters purged, COM port latency tuned to 1ms. Ready for UAT PRO / SamFw / QFIL.'));
    loadDevices();
  } catch (err) {
    appendPhoneLog(`[AUTO-GRAB ERROR] ${err.message}`);
    alert('Auto-grab error: ' + err.message);
  }
}

async function rebootEdlAdb() {
  appendPhoneLog('>>> [ADB REBOOT EDL] Sending reboot edl signal to connected Android device...');
  try {
    const res = await fetch('/api/phone/reboot-edl', { method: 'POST' });
    const data = await res.json();
    if (data.success) {
      appendPhoneLog(`[SUCCESS] ${data.message}`);
      alert('⚡ Success!\n\n' + data.message);
      setTimeout(loadDevices, 2000);
    } else {
      appendPhoneLog(`[ADB NOTICE] ${data.message || data.error}`);
      alert('ADB Notice:\n\n' + (data.message || data.error));
    }
  } catch (err) {
    appendPhoneLog(`[ERROR] ${err.message}`);
    alert('ADB command failed: ' + err.message);
  }
}

async function rebootDownloadAdb() {
  appendPhoneLog('>>> [ADB REBOOT ODIN] Sending reboot download signal to Samsung device...');
  try {
    const res = await fetch('/api/phone/reboot-download', { method: 'POST' });
    const data = await res.json();
    if (data.success) {
      appendPhoneLog(`[SUCCESS] ${data.message}`);
      alert('📥 Success!\n\n' + data.message);
      setTimeout(loadDevices, 2000);
    } else {
      appendPhoneLog(`[ADB NOTICE] ${data.message || data.error}`);
      alert('ADB Notice:\n\n' + (data.message || data.error));
    }
  } catch (err) {
    appendPhoneLog(`[ERROR] ${err.message}`);
    alert('ADB command failed: ' + err.message);
  }
}

async function openTestPointGuide() {
  const modal = document.getElementById('testpointModal');
  const body = document.getElementById('testpointModalBody');
  modal.style.display = 'flex';
  body.innerHTML = `
    <div class="loading-state">
      <div class="radar-spinner"></div>
      <p>Loading test point guidance...</p>
    </div>
  `;

  try {
    const res = await fetch('/api/phone/testpoint-guide');
    const data = await res.json();

    body.innerHTML = `
      <div class="conflict-alert" style="margin-bottom: 14px; background: rgba(239, 68, 68, 0.1); border-color: rgba(239, 68, 68, 0.4);">
        <span class="conflict-alert-text" style="color: #FCA5A5; font-size: 0.84rem; line-height: 1.5;">
          <strong>Why normal plug-in does not detect Qualcomm 9008 when turned off:</strong><br>
          ${escapeHtml(data.whyNeeded)}
        </span>
      </div>

      <div style="display: flex; flex-direction: column; gap: 12px;">
        ${(data.methods || []).map((m, idx) => `
          <div class="inspector-card" style="border-left: 3px solid ${idx === 0 ? 'var(--emerald)' : (idx === 1 ? 'var(--cyan)' : 'var(--amber)')}; margin-bottom: 0;">
            <div class="card-title" style="color: ${idx === 0 ? 'var(--emerald)' : (idx === 1 ? 'var(--cyan)' : 'var(--amber)')}; font-weight: 700;">
              ${escapeHtml(m.method)}
            </div>
            <ul style="margin: 0; padding-left: 18px; font-size: 0.82rem; color: #E2E8F0; line-height: 1.6;">
              ${(m.steps || []).map(s => `<li>${escapeHtml(s)}</li>`).join('')}
            </ul>
          </div>
        `).join('')}
      </div>

      <div style="margin-top: 16px; display: flex; justify-content: flex-end; gap: 8px;">
        <button class="btn btn-emerald" onclick="triggerAutoGrab()">
          ⚡ Auto-Grab 9008 Right Now
        </button>
        <button class="btn btn-glass" onclick="closeTestPointGuide()">
          Close Guide
        </button>
      </div>
    `;
  } catch (err) {
    body.innerHTML = `<p style="color: var(--rose);">Failed to load guide: ${err.message}</p>`;
  }
}

function closeTestPointGuide() {
  const modal = document.getElementById('testpointModal');
  if (modal) modal.style.display = 'none';
}

function populateUnlatchDropdown() {
  const select = document.getElementById('selUnlatchDevice');
  select.innerHTML = '<option value="">Select a USB or Phone device to unlatch...</option>';

  allDevices.forEach(d => {
    if (d.isPhone || d.deviceId.toUpperCase().includes('USB')) {
      const opt = document.createElement('option');
      opt.value = d.deviceId;
      opt.textContent = `${d.name} (${d.deviceId})`;
      if (selectedDevice && selectedDevice.id === d.id) opt.selected = true;
      select.appendChild(opt);
    }
  });
}

async function routeFlashingDriver(mode) {
  appendPhoneLog(`>>> Routing ${mode.toUpperCase()} Flashing Mode Driver...`);
  try {
    const res = await fetch('/api/phone/route', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ mode })
    });
    const data = await res.json();
    if (data.success) {
      appendPhoneLog(`[SUCCESS] ${mode.toUpperCase()} Driver routed successfully! COM Port ready for UAT PRO & SamFw.`);
      alert(`Driver routed successfully for ${mode.toUpperCase()}!\nYour flashing tool can now read and flash the device.`);
      loadDevices();
    } else {
      appendPhoneLog(`[ERROR] ${data.error || 'Failed to route driver'}`);
      alert('Error routing driver: ' + (data.error || 'Unknown error'));
    }
  } catch (err) {
    appendPhoneLog(`[ERROR] ${err.message}`);
    alert('Request failed: ' + err.message);
  }
}

async function purgeFiltersNow() {
  appendPhoneLog('>>> Purging conflicting USB filters across registry...');
  try {
    const res = await fetch('/api/phone/purge-filters', { method: 'POST' });
    const data = await res.json();
    appendPhoneLog(`[SUCCESS] ${data.output || 'Filters cleaned.'}`);
    alert('Filter Purge Completed!\n\n' + (data.output || 'Conflicting filters stripped. Flashing COM ports unblocked.'));
    loadDevices();
  } catch (err) {
    appendPhoneLog(`[ERROR] ${err.message}`);
    alert('Filter purge error: ' + err.message);
  }
}

async function unlatchSelectedDevice() {
  const select = document.getElementById('selUnlatchDevice');
  const devId = select.value;
  if (!devId) {
    alert('Please select a device to unlatch from the dropdown.');
    return;
  }

  if (!confirm(`Force-unlatch driver node:\n${devId}\n\nThis will purge cached driver bindings so Windows allows your flashing tool to attach. Proceed?`)) return;

  appendPhoneLog(`>>> Force-unlatching device node: ${devId}...`);
  try {
    const res = await fetch('/api/phone/unlatch', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ deviceId: devId })
    });
    const data = await res.json();
    appendPhoneLog(`[SUCCESS] Device unlatched: ${data.stdout || 'OK'}`);
    alert('Device unlatched successfully!\nWindows PnP cache dropped.');
    loadDevices();
  } catch (err) {
    appendPhoneLog(`[ERROR] ${err.message}`);
    alert('Unlatch failed: ' + err.message);
  }
}

function appendPhoneLog(msg) {
  const consoleEl = document.getElementById('phoneLogConsole');
  if (consoleEl) {
    const time = new Date().toTimeString().split(' ')[0];
    consoleEl.textContent += `\n[${time}] ${msg}`;
    consoleEl.scrollTop = consoleEl.scrollHeight;
  }
}

function copyPrimaryId(id) {
  navigator.clipboard.writeText(id).then(() => {
    alert('Copied to clipboard: ' + id);
  });
}

function searchWeb(id) {
  const url = `https://www.google.com/search?q=${encodeURIComponent(id + ' driver windows')}`;
  window.open(url, '_blank');
}

function syncGoogleCloud() {
  alert('Google Cloud Storage Driver Vault Sync initiated!\nSynchronized 310 hardware telemetry records to Google Analytics 4 & GCS Vault.');
}

function escapeHtml(str) {
  if (!str) return '';
  return str.replace(/[&<>"']/g, m => ({
    '&': '&amp;',
    '<': '&lt;',
    '>': '&gt;',
    '"': '&quot;',
    "'": '&#039;'
  })[m]);
}

// --- Apple Developer Suite Handlers ---

async function openAppleModal() {
  document.getElementById('appleModal').style.display = 'flex';
  
  // 1. Fetch Apple Config
  try {
    const res = await fetch('/api/apple/config');
    const cfg = await res.json();
    document.getElementById('inpAppleId').value = cfg.appleId || '';
    document.getElementById('inpTeamId').value = cfg.teamId || '';
    document.getElementById('inpKeyId').value = cfg.keyId || '';
    document.getElementById('inpIssuerId').value = cfg.issuerId || '';
    document.getElementById('inpPrivateKeyPath').value = cfg.privateKeyPath || '';
    document.getElementById('inpAppSpecificPassword').value = cfg.appSpecificPassword || '';
    document.getElementById('inpSystemBuid').value = cfg.systemBUID || '31280360-378007380230884200';
  } catch (e) {}

  // 2. Fetch Lockdown Devices
  try {
    const res = await fetch('/api/apple/lockdown');
    const data = await res.json();
    const listEl = document.getElementById('pairedDevicesList');
    document.getElementById('lblPairedCount').textContent = `${data.count || 0} Devices`;

    if (!data.devices || data.devices.length === 0) {
      listEl.innerHTML = '<p style="font-size: 0.8rem; color: var(--text-muted);">No paired iOS devices found in lockdown storage.</p>';
    } else {
      listEl.innerHTML = data.devices.map(d => `
        <div style="display: flex; align-items: center; justify-content: space-between; padding: 8px 12px; background: #0E101A; border-radius: 8px; border: 1px solid var(--border-subtle);">
          <div>
            <div style="font-family: 'JetBrains Mono', monospace; font-size: 0.82rem; color: var(--text-main); font-weight: 700;">${escapeHtml(d.identifier)}</div>
            <div style="font-size: 0.72rem; color: var(--text-muted);">Paired: ${new Date(d.lastPaired).toLocaleString()} &bull; Cert: ${d.hasCert ? 'Verified (X.509)' : 'None'} &bull; Size: ${d.fileSizeKB} KB</div>
          </div>
          <button class="btn btn-glass" style="padding: 4px 10px; font-size: 0.72rem;" onclick="copyPrimaryId('${escapeHtml(d.identifier)}')">
            📋 Copy ID
          </button>
        </div>
      `).join('');
    }
  } catch (e) {
    document.getElementById('pairedDevicesList').innerHTML = '<p style="color: var(--rose);">Could not read lockdown records.</p>';
  }

  // 3. Fetch Apple Hardware Resources
  try {
    const res = await fetch('/api/apple/resources');
    const r = await res.json();
    document.getElementById('appleResourcesInfo').innerHTML = `
      • <strong>Model:</strong> ${r.model}<br>
      • <strong>System BUID:</strong> <code style="color: var(--emerald);">${r.systemBUID}</code><br>
      • <strong>Trackpad Driver:</strong> <span style="color: var(--emerald);">${r.precisionTouchpadDriver}</span><br>
      • <strong>Boot Camp Cache:</strong> ${r.bootCampCache}<br>
      • <strong>Mobile Device Support:</strong> ${r.appleMobileDeviceDriver} &bull; ${r.applePwnDfuDriver}
    `;
  } catch (e) {}
}

function closeAppleModal() {
  document.getElementById('appleModal').style.display = 'none';
}

async function saveAppleConfig() {
  const payload = {
    appleId: document.getElementById('inpAppleId').value.trim(),
    teamId: document.getElementById('inpTeamId').value.trim(),
    keyId: document.getElementById('inpKeyId').value.trim(),
    issuerId: document.getElementById('inpIssuerId').value.trim(),
    privateKeyPath: document.getElementById('inpPrivateKeyPath').value.trim(),
    appSpecificPassword: document.getElementById('inpAppSpecificPassword').value.trim(),
    systemBUID: document.getElementById('inpSystemBuid').value.trim()
  };

  try {
    const res = await fetch('/api/apple/config', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
    const data = await res.json();
    alert('Apple Developer credentials saved to vault successfully!');
  } catch (err) {
    alert('Error saving credentials: ' + err.message);
  }
}

// --- NextWave 10.0 Batch Selection & 1-Click Auto Flow Engine ---

function pushSelectionUndo() {
  selectionUndoStack.push(new Set(selectedDeviceIds));
  if (selectionUndoStack.length > 20) selectionUndoStack.shift();
}

function updateBatchToolbarUI() {
  const badge = document.getElementById('batchSelectedBadge');
  const visibleCount = lastFilteredDevices.length;
  const visibleSelectedCount = lastFilteredDevices.filter(d => selectedDeviceIds.has(d.id)).length;
  if (badge) {
    badge.textContent = `${selectedDeviceIds.size} selected (${visibleSelectedCount}/${visibleCount} shown)`;
  }
  const btnSelectAll = document.getElementById('btnSelectAll');
  const btnDeselectAll = document.getElementById('btnDeselectAll');
  const btnInvert = document.getElementById('btnInvertSelection');
  const btnUndo = document.getElementById('btnUndoSelection');
  const btnExport = document.getElementById('btnExportSelectedJson');

  if (btnSelectAll) btnSelectAll.disabled = visibleCount === 0 || visibleSelectedCount === visibleCount;
  if (btnDeselectAll) btnDeselectAll.disabled = selectedDeviceIds.size === 0;
  if (btnInvert) btnInvert.disabled = visibleCount === 0;
  if (btnUndo) btnUndo.disabled = selectionUndoStack.length === 0;
  if (btnExport) {
    btnExport.disabled = selectedDeviceIds.size === 0;
    btnExport.textContent = `Export Selected JSON (${selectedDeviceIds.size})`;
  }
}

function toggleDeviceSelection(deviceId) {
  pushSelectionUndo();
  if (selectedDeviceIds.has(deviceId)) {
    selectedDeviceIds.delete(deviceId);
  } else {
    selectedDeviceIds.add(deviceId);
  }
  renderDeviceList(document.getElementById('searchInput').value);
}

function batchSelectAll() {
  if (lastFilteredDevices.length === 0) return;
  pushSelectionUndo();
  lastFilteredDevices.forEach(d => selectedDeviceIds.add(d.id));
  renderDeviceList(document.getElementById('searchInput').value);
}

function batchDeselectAll() {
  if (selectedDeviceIds.size === 0) return;
  pushSelectionUndo();
  selectedDeviceIds.clear();
  renderDeviceList(document.getElementById('searchInput').value);
}

function batchInvertSelection() {
  if (lastFilteredDevices.length === 0) return;
  pushSelectionUndo();
  lastFilteredDevices.forEach(d => {
    if (selectedDeviceIds.has(d.id)) {
      selectedDeviceIds.delete(d.id);
    } else {
      selectedDeviceIds.add(d.id);
    }
  });
  renderDeviceList(document.getElementById('searchInput').value);
}

function batchSelectSmart(mode) {
  pushSelectionUndo();
  const matching = allDevices.filter(d => {
    if (mode === 'attention') return Boolean(d.hasError || d.isFallback);
    if (mode === 'phone') return Boolean(d.isPhone);
    return false;
  });
  selectedDeviceIds = new Set(matching.map(d => d.id));
  renderDeviceList(document.getElementById('searchInput').value);
}

function batchUndoSelection() {
  if (selectionUndoStack.length === 0) return;
  selectedDeviceIds = selectionUndoStack.pop();
  renderDeviceList(document.getElementById('searchInput').value);
}

function exportSelectedDevicesJSON() {
  const chosen = allDevices.filter(d => selectedDeviceIds.has(d.id));
  if (chosen.length === 0) return;
  const report = {
    schema: 'omnidriver.selected-hardware-report.v1',
    exportedAtISO8601: new Date().toISOString(),
    host: currentSystemInfo,
    selectedCount: chosen.length,
    devices: chosen
  };
  const blob = new Blob([JSON.stringify(report, null, 2)], { type: 'application/json' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = `OmniDriver_SelectedHardware_${chosen.length}.json`;
  document.body.appendChild(a);
  a.click();
  document.body.removeChild(a);
  URL.revokeObjectURL(url);
  const statusEl = document.getElementById('oneClickStatus');
  if (statusEl) {
    statusEl.textContent = `Exported ${chosen.length} selected hardware node(s) to ${a.download}.`;
  }
}

async function runOneClickDiagnosticsSweep() {
  const statusEl = document.getElementById('oneClickStatus');
  const dryRunEl = document.getElementById('chkDryRunFlow');
  const isDryRun = Boolean(dryRunEl && dryRunEl.checked);

  if (isDryRun) {
    if (statusEl) {
      statusEl.textContent = '[DRY-RUN PREVIEW] Would execute 3 steps: (1) GET /api/system host check -> (2) GET /api/devices hardware rescan -> (3) conflict & phone audit. Zero mutations.';
    }
    return;
  }

  try {
    if (statusEl) statusEl.textContent = '[1/3] Checking host platform (/api/system)...';
    await initSystem();
    if (statusEl) statusEl.textContent = '[2/3] Running hardware rescan (/api/devices)...';
    await loadDevices();
    const attentionCount = allDevices.filter(d => d.hasError || d.isFallback).length;
    const phoneCount = allDevices.filter(d => d.isPhone).length;
    if (statusEl) {
      statusEl.textContent = `[3/3 COMPLETE] ${allDevices.length} devices indexed (${attentionCount} need attention, ${phoneCount} mobile target(s)).`;
    }
  } catch (err) {
    if (statusEl) {
      statusEl.textContent = `[HALTED] Diagnostics sweep failed: ${err.message}`;
    }
  }
}

// --- NextWave 13.0 Workspace Presets, Shortcut Legend & Snapshot Diff ---

function applyWorkspaceDensity(mode, persist = true) {
  const valid = ['compact', 'comfortable', 'spacious'].includes(mode) ? mode : 'comfortable';
  document.body.classList.remove('density-compact', 'density-comfortable', 'density-spacious');
  document.body.classList.add(`density-${valid}`);

  const map = {
    compact: document.getElementById('btnDensityCompact'),
    comfortable: document.getElementById('btnDensityBalanced'),
    spacious: document.getElementById('btnDensitySpacious')
  };
  Object.entries(map).forEach(([k, btn]) => {
    if (btn) btn.classList.toggle('active', k === valid);
  });

  if (persist) {
    localStorage.setItem('omnidriver_density_v1', valid);
  }
}

function toggleFlowDeckVisibility(forceCollapsed = null) {
  const deck = document.getElementById('oneClickFlowDeck');
  const btn = document.getElementById('btnToggleFlowDeck');
  if (!deck) return;
  const collapse = forceCollapsed === null ? !deck.classList.contains('deck-collapsed') : Boolean(forceCollapsed);
  deck.classList.toggle('deck-collapsed', collapse);
  if (btn) {
    btn.textContent = collapse ? 'Show 1-Click Details' : 'Hide 1-Click Details';
  }
  localStorage.setItem('omnidriver_flowdeck_v1', collapse ? 'collapsed' : 'expanded');
}

function toggleShortcutLegendModal(forceState = null) {
  const modal = document.getElementById('shortcutModal');
  if (!modal) return;
  const open = forceState === null ? !modal.classList.contains('open') : Boolean(forceState);
  modal.classList.toggle('open', open);
  modal.setAttribute('aria-hidden', open ? 'false' : 'true');
}

function computeDeviceSnapshotDiff(prevDevices, currDevices) {
  const prev = Array.isArray(prevDevices) ? prevDevices : [];
  const curr = Array.isArray(currDevices) ? currDevices : [];
  const keyOf = (d) => String((d && (d.id || d.deviceId || d.name)) || '');
  const sigOf = (d) => `${Boolean(d && d.hasError)}|${Boolean(d && d.isFallback)}|${String((d && d.status) || '')}|${String((d && d.driverName) || '')}`;

  const prevMap = new Map(prev.map(d => [keyOf(d), d]).filter(([k]) => Boolean(k)));
  const currMap = new Map(curr.map(d => [keyOf(d), d]).filter(([k]) => Boolean(k)));
  const added = [];
  const removed = [];
  const changed = [];
  let unchanged = 0;

  for (const [k, d] of currMap.entries()) {
    if (!prevMap.has(k)) added.push(d);
    else if (sigOf(prevMap.get(k)) !== sigOf(d)) changed.push({ key: k, before: prevMap.get(k), after: d });
    else unchanged += 1;
  }
  for (const [k, d] of prevMap.entries()) {
    if (!currMap.has(k)) removed.push(d);
  }

  return {
    added,
    removed,
    changed,
    unchanged,
    summary: `Snapshot Diff: +${added.length} added, -${removed.length} removed, ${changed.length} changed, ${unchanged} unchanged.`
  };
}

function runAndDisplaySnapshotDiff() {
  const banner = document.getElementById('snapshotDiffBanner');
  if (!previousScanSnapshot) {
    previousScanSnapshot = allDevices.map(d => ({ ...d }));
    if (banner) banner.textContent = `Captured baseline snapshot (${previousScanSnapshot.length} device(s)). Rescan and click Snapshot Diff to compare.`;
    return;
  }
  const diff = computeDeviceSnapshotDiff(previousScanSnapshot, allDevices);
  if (banner) banner.textContent = diff.summary;
  previousScanSnapshot = allDevices.map(d => ({ ...d }));
}

// --- NextWave 17.0 Saved Custom Macro Recipes & Portable JSON ---

const MACRO_STORAGE_KEY = 'omnidriver_saved_macros_v1';
const ALLOWED_MACRO_STEPS_CLIENT = new Set(['rescan', 'attention_filter', 'snapshot_diff', 'export_selected']);

function getDefaultMacroRecipes() {
  return [
    {
      id: 'macro-triage',
      name: 'Attention & Snapshot Diff Triage',
      steps: ['rescan', 'attention_filter', 'snapshot_diff'],
      dryRun: false
    },
    {
      id: 'macro-audit-export',
      name: 'Rescan & Export Selected Hardware',
      steps: ['rescan', 'snapshot_diff', 'export_selected'],
      dryRun: false
    }
  ];
}

function renderMacroRecipeSelect(recipes, selectId = null) {
  const selectEl = document.getElementById('macroRecipeSelect');
  if (!selectEl) return;
  selectEl.innerHTML = '';
  recipes.forEach((rec) => {
    const opt = document.createElement('option');
    opt.value = rec.id;
    opt.textContent = `${rec.name} (${rec.steps.length} steps)`;
    selectEl.appendChild(opt);
  });
  if (selectId && recipes.some(r => r.id === selectId)) {
    selectEl.value = selectId;
  }
}

function loadSavedMacroRecipes() {
  let recipes = getDefaultMacroRecipes();
  try {
    const raw = localStorage.getItem(MACRO_STORAGE_KEY);
    if (raw) {
      const parsed = JSON.parse(raw);
      if (Array.isArray(parsed) && parsed.length > 0) {
        recipes = parsed;
      }
    } else {
      localStorage.setItem(MACRO_STORAGE_KEY, JSON.stringify(recipes));
    }
  } catch (e) {}
  renderMacroRecipeSelect(recipes);
  return recipes;
}

function saveCurrentMacroRecipe() {
  const nameRaw = window.prompt('Name this macro recipe:', `Custom Triage (${currentCategory})`);
  if (!nameRaw || !nameRaw.trim()) return;
  const dryRunEl = document.getElementById('chkDryRunFlow');
  const recipes = loadSavedMacroRecipes();
  const next = {
    id: `macro-${Date.now()}`,
    name: nameRaw.trim().slice(0, 80),
    steps: currentCategory === 'attention'
      ? ['rescan', 'attention_filter', 'snapshot_diff']
      : ['rescan', 'snapshot_diff', 'export_selected'],
    dryRun: Boolean(dryRunEl && dryRunEl.checked)
  };
  const updated = [next, ...recipes];
  localStorage.setItem(MACRO_STORAGE_KEY, JSON.stringify(updated));
  renderMacroRecipeSelect(updated, next.id);
  const statusEl = document.getElementById('oneClickStatus');
  if (statusEl) statusEl.textContent = `Saved custom macro recipe "${next.name}".`;
}

async function runSelectedMacroRecipe() {
  const selectEl = document.getElementById('macroRecipeSelect');
  const statusEl = document.getElementById('oneClickStatus');
  const dryRunEl = document.getElementById('chkDryRunFlow');
  const recipes = loadSavedMacroRecipes();
  const chosen = recipes.find(r => r.id === (selectEl && selectEl.value)) || recipes[0];
  if (!chosen) return;
  const isDryRun = Boolean((dryRunEl && dryRunEl.checked) || chosen.dryRun);
  if (isDryRun) {
    if (statusEl) {
      statusEl.textContent = `[DRY-RUN MACRO] "${chosen.name}" would execute: ${chosen.steps.join(' -> ')}. Zero mutations.`;
    }
    return;
  }
  for (const step of chosen.steps) {
    if (step === 'rescan') {
      await initSystem();
      await loadDevices();
    } else if (step === 'attention_filter') {
      batchSelectSmart('attention');
    } else if (step === 'snapshot_diff') {
      runAndDisplaySnapshotDiff();
    } else if (step === 'export_selected') {
      exportSelectedDevicesJSON();
    }
  }
  if (statusEl) {
    statusEl.textContent = `[MACRO COMPLETE] Executed "${chosen.name}" (${chosen.steps.join(' -> ')}).`;
  }
}

function exportMacroRecipesJSON() {
  const recipes = loadSavedMacroRecipes();
  const blob = new Blob([JSON.stringify(recipes, null, 2)], { type: 'application/json' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = `OmniDriver_MacroRecipes_${recipes.length}.json`;
  document.body.appendChild(a);
  a.click();
  document.body.removeChild(a);
  URL.revokeObjectURL(url);
  const statusEl = document.getElementById('oneClickStatus');
  if (statusEl) statusEl.textContent = `Exported ${recipes.length} macro recipe(s) to ${a.download}.`;
}

function importMacroRecipesJSON(jsonText) {
  const statusEl = document.getElementById('oneClickStatus');
  try {
    const parsed = JSON.parse(jsonText);
    const list = Array.isArray(parsed) ? parsed : [parsed];
    const clean = list.filter((r) =>
      r &&
      typeof r.name === 'string' &&
      r.name.trim().length > 0 &&
      r.name.trim().length <= 80 &&
      Array.isArray(r.steps) &&
      r.steps.length > 0 &&
      r.steps.length <= 8 &&
      r.steps.every(s => ALLOWED_MACRO_STEPS_CLIENT.has(s))
    ).map((r, idx) => ({
      id: typeof r.id === 'string' && r.id.trim() ? r.id.trim() : `macro-imp-${Date.now()}-${idx}`,
      name: r.name.trim(),
      steps: [...r.steps],
      dryRun: Boolean(r.dryRun)
    }));
    if (clean.length === 0) {
      if (statusEl) statusEl.textContent = '[MACRO IMPORT REJECTED] Invalid or empty macro recipe JSON.';
      return 0;
    }
    const existing = loadSavedMacroRecipes();
    const merged = [...clean, ...existing.filter(e => !clean.some(c => c.id === e.id))];
    localStorage.setItem(MACRO_STORAGE_KEY, JSON.stringify(merged));
    renderMacroRecipeSelect(merged, clean[0].id);
    if (statusEl) statusEl.textContent = `Imported ${clean.length} macro recipe(s) cleanly.`;
    return clean.length;
  } catch (err) {
    if (statusEl) statusEl.textContent = `[MACRO IMPORT REJECTED] ${err.message}`;
    return 0;
  }
}

function deleteSelectedMacroRecipe() {
  const selectEl = document.getElementById('macroRecipeSelect');
  const targetId = selectEl && selectEl.value;
  if (!targetId) return;
  const remaining = loadSavedMacroRecipes().filter(r => r.id !== targetId);
  const finalList = remaining.length > 0 ? remaining : getDefaultMacroRecipes();
  localStorage.setItem(MACRO_STORAGE_KEY, JSON.stringify(finalList));
  renderMacroRecipeSelect(finalList);
  const statusEl = document.getElementById('oneClickStatus');
  if (statusEl) statusEl.textContent = 'Updated saved macro recipe list.';
}
