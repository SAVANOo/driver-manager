const $ = (id) => document.getElementById(id);

function appendLog(message) {
  const box = $('activityLog');
  const time = new Date().toLocaleTimeString('pt-BR');
  box.textContent = `[${time}] ${message}\n` + box.textContent;
}

function escapeHtml(value) {
  return String(value ?? '')
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;');
}

async function apiJson(url, options = {}) {
  const response = await fetch(url, {
    headers: { 'Content-Type': 'application/json', ...(options.headers || {}) },
    ...options,
  });
  const data = await response.json().catch(() => ({}));
  if (!response.ok) {
    throw new Error(data.error || data.message || `HTTP ${response.status}`);
  }
  return data;
}

function setupTabs() {
  document.querySelectorAll('.tab').forEach((btn) => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('.tab').forEach((t) => t.classList.remove('active'));
      document.querySelectorAll('.tab-content').forEach((c) => c.classList.remove('active'));
      btn.classList.add('active');
      $(`tab-${btn.dataset.tab}`).classList.add('active');
    });
  });
}

async function loadHealth() {
  const data = await apiJson('/api/health');
  const badge = $('privilegeBadge');
  if (data.isAdministrator) {
    badge.textContent = 'Modo Administrador';
    badge.className = 'pill pill-ok';
  } else {
    badge.textContent = 'Modo Leitura (Sem Admin)';
    badge.className = 'pill pill-warn';
  }
}

async function loadInventory() {
  const search = encodeURIComponent($('invSearch').value.trim());
  const faultyOnly = $('invFaultyOnly').checked;
  const data = await apiJson(`/api/inventory?faultyOnly=${faultyOnly}&search=${search}`);

  $('kpiTotalDevices').textContent = data.summary.total;
  $('kpiFaulty').textContent = data.summary.missing + data.summary.faulty;

  const tbody = $('inventoryTableBody');
  if (!data.items.length) {
    tbody.innerHTML = '<tr><td colspan="7" class="muted">Nenhum dispositivo encontrado.</td></tr>';
    return;
  }

  tbody.innerHTML = data.items.map((item) => {
    const dev = item.device;
    const drv = item.installedDriver;
    const pillClass = dev.status === 'Ok' ? 'pill-ok' : dev.status === 'MissingDriver' || dev.status === 'Faulty' ? 'pill-danger' : 'pill-warn';
    return `
      <tr>
        <td><span class="pill ${pillClass}">${escapeHtml(dev.status)}</span></td>
        <td>${escapeHtml(dev.deviceClass || '-')}</td>
        <td>${escapeHtml(dev.name)}</td>
        <td>${escapeHtml(drv?.driverVersion || '-')}</td>
        <td>${escapeHtml(drv?.driverDate || '-')}</td>
        <td>${escapeHtml(drv?.infName || '-')}</td>
        <td class="muted">${escapeHtml(dev.hardwareIds?.[0] || '-')}</td>
      </tr>`;
  }).join('');
}

async function runScan() {
  const policy = $('policySelect').value;
  const includeGames = $('chkGames').checked;
  const includeCatalog = $('chkCatalog').checked;
  const online = $('chkOnline').checked;

  $('scanStatusText').textContent = 'Escaneando hardware, drivers e runtimes...';
  appendLog(`Iniciando scan (${policy})...`);

  const data = await apiJson(`/api/scan?policy=${policy}&includeGames=${includeGames}&includeCatalog=${includeCatalog}&online=${online}`);
  $('kpiPending').textContent = data.summary.total;
  $('kpiGames').textContent = data.summary.gameRuntime;
  $('scanStatusText').textContent = `Concluído: ${data.summary.total} pendência(s) encontrada(s).`;

  const tbody = $('scanTableBody');
  if (!data.candidates.length) {
    tbody.innerHTML = '<tr><td colspan="7" class="muted">Nenhuma pendência encontrada.</td></tr>';
    return;
  }

  tbody.innerHTML = data.candidates.map((c) => {
    const name = c.inventoryItem?.device?.name || c.package.title;
    const curVer = c.inventoryItem?.installedDriver?.driverVersion || '-';
    const nextVer = c.package.version || '-';
    const whql = c.package.isWhql ? 'Sim' : 'Não';
    const pkgId = escapeHtml(c.package.packageId);

    return `
      <tr>
        <td><span class="pill pill-warn">${escapeHtml(c.classification)}</span></td>
        <td>${escapeHtml(c.package.source)}</td>
        <td>${escapeHtml(name)}</td>
        <td>${escapeHtml(curVer)}</td>
        <td>${escapeHtml(nextVer)}</td>
        <td>${whql}</td>
        <td>
          <button class="btn btn-primary btn-sm" onclick="applyUpdate('${pkgId}')">Aplicar</button>
          <button class="btn btn-secondary btn-sm" onclick="ignoreTarget('${pkgId}')">Ignorar</button>
        </td>
      </tr>`;
  }).join('');
}

window.applyUpdate = async (packageId) => {
  const dryRun = $('chkDryRun').checked;
  const policy = $('policySelect').value;
  const includeGames = $('chkGames').checked;
  const includeCatalog = $('chkCatalog').checked;
  const online = $('chkOnline').checked;

  try {
    const res = await apiJson('/api/update', {
      method: 'POST',
      body: JSON.stringify({ packageId, policy, includeGames, includeCatalog, online, createRestorePoint: true, dryRun }),
    });
    appendLog(res.message || 'Operação concluída.');
    await loadHistory();
  } catch (err) {
    appendLog(`Erro ao aplicar ${packageId}: ${err.message}`);
  }
};

window.ignoreTarget = async (targetKey) => {
  try {
    await apiJson('/api/ignore', {
      method: 'POST',
      body: JSON.stringify({ targetKey, reason: 'Ignorado via Web UI' }),
    });
    appendLog(`Ignorado: ${targetKey}`);
    await loadIgnore();
    await runScan();
  } catch (err) {
    appendLog(`Erro ao ignorar: ${err.message}`);
  }
};

async function loadHistory() {
  const entries = await apiJson('/api/history?limit=50');
  const tbody = $('historyTableBody');
  if (!entries.length) {
    tbody.innerHTML = '<tr><td colspan="7" class="muted">Nenhum registro no histórico.</td></tr>';
    return;
  }

  tbody.innerHTML = entries.map((e) => {
    const canRollback = e.rollbackAvailable
      ? `<button class="btn btn-secondary btn-sm" onclick="runRollback(${e.id})">Rollback</button>`
      : '<span class="muted">-</span>';
    return `
      <tr>
        <td>${e.id}</td>
        <td>${escapeHtml(new Date(e.operationDate).toLocaleString('pt-BR'))}</td>
        <td>${escapeHtml(e.status)}</td>
        <td>${escapeHtml(e.deviceName)}</td>
        <td>${escapeHtml(e.previousVersion || '-')}</td>
        <td>${escapeHtml(e.newVersion || '-')}</td>
        <td>${canRollback}</td>
      </tr>`;
  }).join('');
}

window.runRollback = async (id) => {
  const dryRun = $('chkDryRun').checked;
  try {
    const res = await apiJson(`/api/rollback/${id}`, {
      method: 'POST',
      body: JSON.stringify({ dryRun }),
    });
    appendLog(res.message);
    await loadHistory();
  } catch (err) {
    appendLog(`Erro no rollback #${id}: ${err.message}`);
  }
};

async function loadIgnore() {
  const items = await apiJson('/api/ignore');
  const tbody = $('ignoreTableBody');
  if (!items.length) {
    tbody.innerHTML = '<tr><td colspan="4" class="muted">Nenhuma chave ignorada.</td></tr>';
    return;
  }

  tbody.innerHTML = items.map((i) => `
    <tr>
      <td>${escapeHtml(i.targetKey)}</td>
      <td>${escapeHtml(i.reason || '-')}</td>
      <td>${escapeHtml(new Date(i.createdAt).toLocaleDateString('pt-BR'))}</td>
      <td><button class="btn btn-secondary btn-sm" onclick="removeIgnore('${encodeURIComponent(i.targetKey)}')">Remover</button></td>
    </tr>`).join('');
}

window.removeIgnore = async (encodedKey) => {
  try {
    await apiJson(`/api/ignore/${encodedKey}`, { method: 'DELETE' });
    appendLog(`Chave removida dos ignorados.`);
    await loadIgnore();
  } catch (err) {
    appendLog(`Erro ao remover: ${err.message}`);
  }
};

async function init() {
  setupTabs();
  $('btnScanNow').addEventListener('click', () => runScan().catch((e) => appendLog(e.message)));
  $('btnLoadInventory').addEventListener('click', () => loadInventory().catch((e) => appendLog(e.message)));
  $('btnLoadHistory').addEventListener('click', () => loadHistory().catch((e) => appendLog(e.message)));
  $('btnBackupAllDry').addEventListener('click', async () => {
    try {
      const res = await apiJson('/api/backup', {
        method: 'POST',
        body: JSON.stringify({ all: true, createRestorePoint: true, dryRun: true }),
      });
      appendLog(res.message);
    } catch (e) {
      appendLog(e.message);
    }
  });
  $('btnAddIgnore').addEventListener('click', async () => {
    const targetKey = $('ignoreKeyInput').value.trim();
    const reason = $('ignoreReasonInput').value.trim();
    if (!targetKey) return;
    await apiJson('/api/ignore', { method: 'POST', body: JSON.stringify({ targetKey, reason }) });
    $('ignoreKeyInput').value = '';
    $('ignoreReasonInput').value = '';
    appendLog(`Adicionado aos ignorados: ${targetKey}`);
    await loadIgnore();
  });

  await loadHealth();
  await Promise.all([loadInventory(), loadHistory(), loadIgnore()]);
  await runScan();
}

init().catch((err) => appendLog(`Erro inicial: ${err.message}`));
