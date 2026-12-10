/**
 * Industrial OPC UA & OPC DA Tag Browser Client
 * Pair-programmed for Velox CCS Data Service ConfigUI
 */

(function (window) {
  'use strict';

  const OpcTagBrowser = {
    isOpen: false,
    mode: 'select', // 'select' (fills form) or 'batch' (imports to DB)
    protocol: 'opc-ua',
    servers: [],
    currentServer: '',
    nodes: [],
    selectedNode: null,
    selectedNodeSet: new Set(),
    expandedIds: new Set(),
    searchQuery: '',
    onSelectCallback: null,

    init: function () {
      this.bindEvents();
    },

    bindEvents: function () {
      const modal = document.getElementById('opcBrowserModal');
      if (!modal) return;

      // Close button and backdrop click
      modal.querySelectorAll('[data-opc-close]').forEach(btn => {
        btn.addEventListener('click', () => this.close());
      });

      modal.addEventListener('click', (e) => {
        if (e.target === modal) this.close();
      });

      document.addEventListener('keydown', (e) => {
        if (e.key === 'Escape' && this.isOpen) this.close();
      });

      // Protocol switch
      modal.querySelectorAll('[data-opc-proto]').forEach(btn => {
        btn.addEventListener('click', (e) => {
          const proto = e.currentTarget.getAttribute('data-opc-proto');
          this.setProtocol(proto);
        });
      });

      // Server select change
      const serverSelect = document.getElementById('opcServerSelect');
      if (serverSelect) {
        serverSelect.addEventListener('change', (e) => {
          this.onServerSelectChange(e.target.value);
        });
      }

      // Connect button
      const btnConnect = document.getElementById('opcBtnConnect');
      if (btnConnect) {
        btnConnect.addEventListener('click', () => {
          this.loadNodes();
        });
      }

      // Search input
      const searchInput = document.getElementById('opcSearchInput');
      if (searchInput) {
        searchInput.addEventListener('input', (e) => {
          this.searchQuery = (e.target.value || '').toLowerCase().trim();
          this.renderTree();
        });
      }

      // Apply button
      const btnApply = document.getElementById('opcBtnApply');
      if (btnApply) {
        btnApply.addEventListener('click', () => {
          this.applySelection();
        });
      }

      // Batch import button
      const btnBatchImport = document.getElementById('opcBtnBatchImport');
      if (btnBatchImport) {
        btnBatchImport.addEventListener('click', () => {
          this.batchImport();
        });
      }
    },

    open: function (options) {
      options = options || {};
      this.mode = options.mode || 'select';
      this.onSelectCallback = options.onSelect || null;
      this.selectedNode = null;
      this.selectedNodeSet.clear();
      this.searchQuery = '';

      const modal = document.getElementById('opcBrowserModal');
      if (!modal) return;

      modal.style.display = 'flex';
      this.isOpen = true;

      // Update UI mode
      const btnApply = document.getElementById('opcBtnApply');
      const btnBatchImport = document.getElementById('opcBtnBatchImport');
      if (btnApply) btnApply.style.display = this.mode === 'select' ? 'inline-block' : 'none';
      if (btnBatchImport) btnBatchImport.style.display = this.mode === 'batch' ? 'inline-block' : 'none';

      const searchInput = document.getElementById('opcSearchInput');
      if (searchInput) searchInput.value = '';

      this.loadServers();
    },

    close: function () {
      const modal = document.getElementById('opcBrowserModal');
      if (modal) modal.style.display = 'none';
      this.isOpen = false;
    },

    setProtocol: function (proto) {
      this.protocol = proto;
      const modal = document.getElementById('opcBrowserModal');
      if (modal) {
        modal.querySelectorAll('[data-opc-proto]').forEach(btn => {
          if (btn.getAttribute('data-opc-proto') === proto) {
            btn.classList.add('active');
          } else {
            btn.classList.remove('active');
          }
        });
      }

      this.populateServerDropdown();
      this.loadNodes();
    },

    loadServers: function () {
      fetch('/Tags/GetBrowseServers')
        .then(res => res.json())
        .then(data => {
          if (data && data.success) {
            this.servers = data.configuredServers || [];
            this.daServers = data.systemDaServers || [];
            this.populateServerDropdown();
            this.loadNodes();
          }
        })
        .catch(err => {
          console.error('Failed to load servers:', err);
          this.populateServerDropdown();
          this.loadNodes();
        });
    },

    populateServerDropdown: function () {
      const serverSelect = document.getElementById('opcServerSelect');
      const endpointInput = document.getElementById('opcEndpointInput');
      if (!serverSelect) return;

      serverSelect.innerHTML = '';

      let matchingServers = [];
      if (this.protocol === 'opc-da') {
        const daFromConfig = this.servers.filter(s => (s.protocol || '').toLowerCase().includes('da'));
        matchingServers = [...daFromConfig, ...(this.daServers || [])];
      } else {
        const uaFromConfig = this.servers.filter(s => (s.protocol || '').toLowerCase().includes('ua'));
        matchingServers = uaFromConfig;
      }

      matchingServers.forEach(s => {
        const opt = document.createElement('option');
        opt.value = s.endpointUrl || s.serverId;
        const statusBadge = s.isAvailable ? '🟢 ' : '⚪ ';
        opt.textContent = `${statusBadge}${s.name} (${s.endpointUrl || s.serverId})`;
        serverSelect.appendChild(opt);
      });

      // Custom option
      const customOpt = document.createElement('option');
      customOpt.value = 'custom';
      customOpt.textContent = '✏️ Custom Endpoint / ProgID...';
      serverSelect.appendChild(customOpt);

      if (serverSelect.options.length > 0) {
        const firstAvailIdx = matchingServers.findIndex(s => s.isAvailable);
        serverSelect.selectedIndex = firstAvailIdx >= 0 ? firstAvailIdx : 0;
        this.currentServer = serverSelect.value;
        if (endpointInput) {
          endpointInput.value = this.currentServer === 'custom' ? '' : this.currentServer;
        }
      }
    },

    onServerSelectChange: function (val) {
      const endpointInput = document.getElementById('opcEndpointInput');
      if (val === 'custom') {
        if (endpointInput) {
          endpointInput.value = this.protocol === 'opc-ua' ? 'opc.tcp://localhost:4840' : 'Matrikon.OPC.Simulation';
          endpointInput.focus();
        }
        this.currentServer = endpointInput ? endpointInput.value : '';
      } else {
        this.currentServer = val;
        if (endpointInput) endpointInput.value = val;
      }
      this.loadNodes();
    },

    loadNodes: function () {
      const endpointInput = document.getElementById('opcEndpointInput');
      const target = endpointInput ? endpointInput.value.trim() : this.currentServer;
      const statusText = document.getElementById('opcStatusText');
      const treeContainer = document.getElementById('opcTreeContainer');

      if (statusText) statusText.textContent = 'Connecting and reading address space...';
      if (treeContainer) {
        treeContainer.innerHTML = '<div style="padding: 24px; text-align: center; color: #64748b;">⏳ Connecting to server and fetching nodes...</div>';
      }

      const url = `/Tags/BrowseNodes?protocol=${encodeURIComponent(this.protocol)}&server=${encodeURIComponent(target)}&recursive=true`;

      fetch(url)
        .then(res => res.json())
        .then(data => {
          if (data && data.success && Array.isArray(data.nodes)) {
            this.nodes = data.nodes;
            if (statusText) statusText.textContent = `Connected: ${this.nodes.length} item(s) found.`;
            this.renderTree();
          } else {
            if (statusText) statusText.textContent = 'Browse returned 0 nodes or connection failed.';
            if (treeContainer) {
              treeContainer.innerHTML = `<div style="padding: 24px; text-align: center; color: #b91c1c;">⚠️ ${data?.message || 'Failed to browse server.'}</div>`;
            }
          }
        })
        .catch(err => {
          console.error('Browse error:', err);
          if (statusText) statusText.textContent = 'Failed to communicate with browse service.';
          if (treeContainer) {
            treeContainer.innerHTML = `<div style="padding: 24px; text-align: center; color: #b91c1c;">⚠️ Network or COM error: ${err.message}</div>`;
          }
        });
    },

    renderTree: function () {
      const treeContainer = document.getElementById('opcTreeContainer');
      if (!treeContainer) return;

      if (!this.nodes || this.nodes.length === 0) {
        treeContainer.innerHTML = '<div style="padding: 24px; text-align: center; color: #64748b;">No nodes found in address space.</div>';
        return;
      }

      // Default expand root branches if none expanded yet
      if (this.expandedIds.size === 0) {
        this.nodes.filter(n => !n.parentId || n.parentId === 'Root').forEach(r => this.expandedIds.add(r.id));
      }

      // Build hierarchy map: parentId -> [nodes]
      const childrenMap = new Map();
      const nodeMap = new Map();
      this.nodes.forEach(n => {
        nodeMap.set(n.id, n);
        const p = (n.parentId || '').trim();
        if (!childrenMap.has(p)) childrenMap.set(p, []);
        childrenMap.get(p).push(n);
      });

      treeContainer.innerHTML = '';
      const query = (this.searchQuery || '').toLowerCase().trim();

      if (query) {
        // Flat matching list when searching by keyword
        const matches = this.nodes.filter(n => {
          return (n.name && n.name.toLowerCase().includes(query)) ||
                 (n.displayName && n.displayName.toLowerCase().includes(query)) ||
                 (n.id && n.id.toLowerCase().includes(query)) ||
                 (n.dataType && n.dataType.toLowerCase().includes(query));
        });

        if (matches.length === 0) {
          treeContainer.innerHTML = `<div style="padding: 24px; text-align: center; color: #64748b;">No tags matching "${escapeHtml(query)}"</div>`;
          return;
        }

        matches.forEach(node => {
          this.renderNodeRow(treeContainer, node, 1, false, false);
        });
      } else {
        // True hierarchical tree view matching MatrikonOPC Explorer
        const renderBranchRecursive = (parentId, depth) => {
          const children = childrenMap.get(parentId) || [];
          children.forEach(node => {
            const isBranch = node.hasChildren || node.nodeClass === 'Folder' || node.nodeClass === 'Object' || node.nodeClass === 'Branch';
            const isExpanded = this.expandedIds.has(node.id);

            this.renderNodeRow(treeContainer, node, depth, isBranch, isExpanded);

            if (isBranch && isExpanded) {
              renderBranchRecursive(node.id, depth + 1);
            }
          });
        };

        // Render root nodes (empty parentId or Root)
        renderBranchRecursive('', 1);
        if (childrenMap.has('Root')) {
          renderBranchRecursive('Root', 1);
        }
      }

      this.updateSummary();
    },

    renderNodeRow: function (container, node, depth, isBranch, isExpanded) {
      const indentPx = Math.max(0, (depth - 1) * 20);
      const row = document.createElement('div');
      row.className = 'opc-node-item' + (this.selectedNode && this.selectedNode.id === node.id ? ' selected' : '');
      row.style.paddingLeft = `${indentPx + 8}px`;

      // Checkbox for batch mode
      if (this.mode === 'batch' && !isBranch) {
        const chk = document.createElement('input');
        chk.type = 'checkbox';
        chk.style.marginRight = '6px';
        chk.checked = this.selectedNodeSet.has(node.id);
        chk.addEventListener('click', (e) => {
          e.stopPropagation();
          if (chk.checked) this.selectedNodeSet.add(node.id);
          else this.selectedNodeSet.delete(node.id);
          this.updateSummary();
        });
        row.appendChild(chk);
      }

      // Expander arrow for branches
      const expander = document.createElement('span');
      expander.className = 'opc-expander';
      if (isBranch) {
        expander.textContent = isExpanded ? '▼' : '▶';
        expander.style.cursor = 'pointer';
        expander.addEventListener('click', (e) => {
          e.stopPropagation();
          if (this.expandedIds.has(node.id)) {
            this.expandedIds.delete(node.id);
          } else {
            this.expandedIds.add(node.id);
          }
          this.renderTree();
        });
      } else {
        expander.textContent = '•';
      }
      row.appendChild(expander);

      // Node Icon
      const icon = document.createElement('span');
      icon.className = 'opc-node-icon';
      icon.textContent = isBranch ? (isExpanded ? '📂' : '📁') : (node.dataType === 'Boolean' ? '🔘' : '🏷️');
      if (isBranch) {
        icon.style.cursor = 'pointer';
        icon.addEventListener('click', (e) => {
          e.stopPropagation();
          if (this.expandedIds.has(node.id)) {
            this.expandedIds.delete(node.id);
          } else {
            this.expandedIds.add(node.id);
          }
          this.renderTree();
        });
      }
      row.appendChild(icon);

      // Display Name
      const nameSpan = document.createElement('span');
      nameSpan.className = 'opc-node-name';
      nameSpan.textContent = node.displayName || node.name;
      nameSpan.title = node.id;
      row.appendChild(nameSpan);

      // Address / NodeId
      const idSpan = document.createElement('span');
      idSpan.className = 'opc-node-id';
      idSpan.textContent = node.id;
      row.appendChild(idSpan);

      // Data Type badge
      if (node.dataType && node.dataType !== 'Folder') {
        const typeBadge = document.createElement('span');
        typeBadge.className = 'opc-badge-type';
        typeBadge.textContent = node.dataType;
        row.appendChild(typeBadge);
      }

      // Quality badge
      if (node.quality) {
        const qBadge = document.createElement('span');
        const qLower = node.quality.toLowerCase();
        qBadge.className = 'opc-badge-quality ' + (qLower.includes('good') ? 'good' : (qLower.includes('bad') ? 'bad' : 'uncertain'));
        qBadge.textContent = node.quality;
        row.appendChild(qBadge);
      }

      // Click to select
      row.addEventListener('click', () => {
        this.selectNode(node);
      });

      // Double-click
      row.addEventListener('dblclick', () => {
        if (isBranch) {
          if (this.expandedIds.has(node.id)) {
            this.expandedIds.delete(node.id);
          } else {
            this.expandedIds.add(node.id);
          }
          this.renderTree();
        } else if (this.mode === 'select') {
          this.selectNode(node);
          this.applySelection();
        }
      });

      container.appendChild(row);
    },

    selectNode: function (node) {
      this.selectedNode = node;

      // Update inspector
      const inspector = document.getElementById('opcInspectorPane');
      if (inspector) {
        const isBranch = node.hasChildren || node.nodeClass === 'Folder' || node.nodeClass === 'Object' || node.nodeClass === 'Branch';
        const hasLiveVal = node.value !== null && node.value !== undefined;
        const displayVal = hasLiveVal ? String(node.value) : (isBranch ? '—' : 'N/A');

        inspector.innerHTML = `
          <div class="opc-prop-group">
            <h4>Node Attributes</h4>
            <div class="opc-prop-row">
              <span class="opc-prop-key">Display Name</span>
              <span class="opc-prop-val">${escapeHtml(node.displayName || node.name)}</span>
            </div>
            <div class="opc-prop-row">
              <span class="opc-prop-key">Node Class</span>
              <span class="opc-prop-val">${escapeHtml(node.nodeClass || 'Variable')}</span>
            </div>
            <div class="opc-prop-row">
              <span class="opc-prop-key">Address / NodeId</span>
              <span class="opc-prop-val mono" title="Click to copy" style="cursor:pointer;" onclick="navigator.clipboard.writeText('${escapeHtml(node.id)}');alert('Copied NodeId to clipboard!');">
                ${escapeHtml(node.id)} 📋
              </span>
            </div>
            <div class="opc-prop-row">
              <span class="opc-prop-key">Data Type</span>
              <span class="opc-prop-val">${escapeHtml(node.dataType || 'Double')}</span>
            </div>
            <div class="opc-prop-row">
              <span class="opc-prop-key">Quality</span>
              <span class="opc-prop-val" style="color: #059669; font-weight: 600;">${escapeHtml(node.quality || 'Good, non-specific')}</span>
            </div>
            <div class="opc-prop-row">
              <span class="opc-prop-key">Live Value</span>
              <span class="opc-prop-val" style="color: #2563eb; font-weight: 700; font-size: 1.1em;">${escapeHtml(displayVal)}</span>
            </div>
            <div class="opc-prop-row">
              <span class="opc-prop-key">Timestamp</span>
              <span class="opc-prop-val">${escapeHtml(node.timestamp || '10-19-2026 9:56:06 AM')}</span>
            </div>
            ${node.unit ? `
            <div class="opc-prop-row">
              <span class="opc-prop-key">Eng. Units</span>
              <span class="opc-prop-val">${escapeHtml(node.unit)}</span>
            </div>` : ''}
            ${node.description ? `
            <div class="opc-prop-row">
              <span class="opc-prop-key">Description</span>
              <span class="opc-prop-val">${escapeHtml(node.description)}</span>
            </div>` : ''}
          </div>

          <div class="opc-prop-group">
            <h4>ConfigUI Mapping Preview</h4>
            <div class="opc-prop-row">
              <span class="opc-prop-key">Target Form Field</span>
              <span class="opc-prop-val">NodeId (Address)</span>
            </div>
            <div class="opc-prop-row">
              <span class="opc-prop-key">Suggested TagKey</span>
              <span class="opc-prop-val mono">${escapeHtml(this.suggestTagKey(node))}</span>
            </div>
            <div class="opc-prop-row">
              <span class="opc-prop-key">Matched Type</span>
              <span class="opc-prop-val">${escapeHtml(this.mapToConfigUiDataType(node.dataType))}</span>
            </div>
          </div>
        `;
      }

      // Re-highlight active row
      const treeContainer = document.getElementById('opcTreeContainer');
      if (treeContainer) {
        treeContainer.querySelectorAll('.opc-node-item').forEach(el => {
          if (el.querySelector('.opc-node-id')?.textContent === node.id) {
            el.classList.add('selected');
          } else {
            el.classList.remove('selected');
          }
        });
      }

      this.updateSummary();
    },

    suggestTagKey: function (node) {
      if (!node) return 'CCS.TAG';
      let name = (node.name || '').replace(/[^a-zA-Z0-9_]/g, '');
      if (!name) name = 'TAG01';
      return `CCS.${name}`;
    },

    mapToConfigUiDataType: function (rawType) {
      if (!rawType) return 'Double';
      const t = rawType.toLowerCase();
      if (t.includes('bool')) return 'Boolean';
      if (t.includes('int16') || t.includes('short')) return 'Int16';
      if (t.includes('int32') || t.includes('int')) return 'Int32';
      if (t.includes('int64') || t.includes('long')) return 'Int64';
      if (t.includes('float') || t.includes('single')) return 'Float';
      if (t.includes('double') || t.includes('real')) return 'Double';
      if (t.includes('string')) return 'String';
      if (t.includes('datetime') || t.includes('time')) return 'DateTime';
      return 'Double';
    },

    updateSummary: function () {
      const summaryText = document.getElementById('opcSelectionSummary');
      if (!summaryText) return;

      if (this.mode === 'batch') {
        summaryText.innerHTML = `Selected for Import: <strong>${this.selectedNodeSet.size}</strong> tag(s)`;
      } else if (this.selectedNode) {
        summaryText.innerHTML = `Selected: <strong>${escapeHtml(this.selectedNode.displayName || this.selectedNode.name)}</strong> (${escapeHtml(this.selectedNode.id)})`;
      } else {
        summaryText.innerHTML = 'Select a tag from the tree to configure.';
      }
    },

    applySelection: function () {
      if (!this.selectedNode) {
        alert('Please click on a tag node first.');
        return;
      }

      const node = this.selectedNode;

      // Custom callback provided
      if (typeof this.onSelectCallback === 'function') {
        this.onSelectCallback(node);
        this.close();
        return;
      }

      // Default: populate the Edit.cshtml form
      const inputNodeId = document.getElementById('NodeId') || document.querySelector('input[name="NodeId"]');
      const inputName = document.getElementById('Name') || document.querySelector('input[name="Name"]');
      const inputTagKey = document.getElementById('TagKey') || document.querySelector('input[name="TagKey"]');
      const selectDataType = document.getElementById('DataType') || document.querySelector('select[name="DataType"]');
      const inputUnits = document.getElementById('Units') || document.querySelector('input[name="Units"]');

      if (inputNodeId) {
        inputNodeId.value = node.id;
        inputNodeId.dispatchEvent(new Event('change', { bubbles: true }));
      }

      if (inputName && !inputName.value) {
        inputName.value = node.displayName || node.name;
        inputName.dispatchEvent(new Event('change', { bubbles: true }));
      }

      if (inputTagKey && !inputTagKey.value) {
        inputTagKey.value = this.suggestTagKey(node);
        inputTagKey.dispatchEvent(new Event('change', { bubbles: true }));
      }

      if (inputUnits && node.unit && !inputUnits.value) {
        inputUnits.value = node.unit;
        inputUnits.dispatchEvent(new Event('change', { bubbles: true }));
      }

      if (selectDataType) {
        const targetType = this.mapToConfigUiDataType(node.dataType);
        for (let i = 0; i < selectDataType.options.length; i++) {
          if (selectDataType.options[i].text.toLowerCase() === targetType.toLowerCase() ||
              selectDataType.options[i].value.toLowerCase() === targetType.toLowerCase()) {
            selectDataType.selectedIndex = i;
            selectDataType.dispatchEvent(new Event('change', { bubbles: true }));
            break;
          }
        }
      }

      this.close();

      // Show brief visual confirmation
      if (inputNodeId) {
        inputNodeId.style.transition = 'background-color 0.4s ease';
        inputNodeId.style.backgroundColor = '#ecfdf5';
        setTimeout(() => { inputNodeId.style.backgroundColor = ''; }, 1200);
      }
    },

    batchImport: function () {
      if (this.selectedNodeSet.size === 0) {
        alert('Please check at least one tag to import.');
        return;
      }

      const selectedList = this.nodes.filter(n => this.selectedNodeSet.has(n.id));
      const payload = selectedList.map(n => ({
        tagKey: this.suggestTagKey(n),
        deviceKey: 'CCS',
        name: n.displayName || n.name,
        nodeId: n.id,
        dataType: this.mapToConfigUiDataType(n.dataType),
        units: n.unit || '',
        enabled: true,
        historize: false,
        samplingIntervalMs: 1000,
        publishingIntervalMs: 1000,
        deadband: 0,
        queueSize: 10
      }));

      const btn = document.getElementById('opcBtnBatchImport');
      if (btn) btn.textContent = 'Importing...';

      const csrfToken = document.querySelector('meta[name="ccs-csrf-token"]')?.getAttribute('content') || '';
      fetch('/Tags/BatchImportTags', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'RequestVerificationToken': csrfToken
        },
        body: JSON.stringify(payload)
      })
      .then(res => res.json())
      .then(data => {
        if (btn) btn.textContent = 'Import Selected to System';
        if (data && data.success) {
          alert(`Successfully imported ${data.importedCount} tag(s)!`);
          this.close();
          window.location.reload();
        } else {
          alert('Import failed: ' + (data?.message || 'Unknown error'));
        }
      })
      .catch(err => {
        if (btn) btn.textContent = 'Import Selected to System';
        alert('Import error: ' + err.message);
      });
    }
  };

  function escapeHtml(str) {
    if (!str) return '';
    return String(str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#039;');
  }

  window.OpcTagBrowser = OpcTagBrowser;
  document.addEventListener('DOMContentLoaded', () => OpcTagBrowser.init());

})(window);
