(function() {
  /* ---------- Authenticated Workspace State (Database + Session + MemoryCache) ---------- */
  let reportsData = [];
  let workspaceState = null;
  let signalrConnection = null;

  /* ---------- Toast System ---------- */
  const toastEl = document.getElementById('pa-feedback-toast');
  let toastTimer = null;
  function showToast(msg) {
    if (!toastEl) return;
    toastEl.textContent = msg;
    toastEl.classList.add('show');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => {
      toastEl.classList.remove('show');
    }, 3200);
  }

  /* ---------- SignalR Real-Time Notifications ---------- */
  async function connectSignalR() {
    if (!window.__PULSE_AUTH__ || typeof signalR === 'undefined') return;
    if (signalrConnection && signalrConnection.state === signalR.HubConnectionState.Connected) return;

    try {
      signalrConnection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/notifications')
        .withAutomaticReconnect()
        .build();

      signalrConnection.on('ReceiveNotification', notification => {
        if (notification && notification.message) {
          showToast(notification.message);
        }
      });

      await signalrConnection.start();
    } catch (err) {
      console.warn('SignalR connection warning:', err);
    }
  }

  /* ---------- Sync Workspace from ASP.NET Core Controller ---------- */
  async function syncWorkspaceFromServer() {
    if (!window.__PULSE_AUTH__) return;
    try {
      const res = await fetch('/Workspace/State', { credentials: 'same-origin' });
      if (res.status === 401) {
        window.__PULSE_AUTH__ = false;
        return;
      }
      if (!res.ok) return;

      const payload = await res.json();
      if (payload && payload.state) {
        workspaceState = payload.state;
        if (Array.isArray(workspaceState.reports)) {
          reportsData = workspaceState.reports;
        }
        if (workspaceState.user) {
          window.__INITIAL_USER__ = workspaceState.user.name || window.__INITIAL_USER__;
          window.__INITIAL_EMAIL__ = workspaceState.user.email || window.__INITIAL_EMAIL__;
        }
        syncUserProfile();
        applyPersistedWorkspaceUI(workspaceState, payload.session);
        renderDashboardMoments();
        updateMetricCardsFromReports();
        if (location.hash === '#dashboard' || location.hash === '#my-pulse' || !location.hash) {
          renderDashChart();
        } else if (location.hash === '#health') {
          renderSleepChart();
        } else if (location.hash === '#reports' || location.hash === '#problems') {
          renderReportsList();
        }
      }
    } catch (e) {
      console.error('Workspace sync error:', e);
    }
  }

  function applyPersistedWorkspaceUI(state, session) {
    // 1. Feeling selector (no default forced if user hasn't logged a feeling yet)
    const feeling = (session && session.currentFeeling) || (state.profile && state.profile.CurrentFeeling) || '';
    document.querySelectorAll('#pa-feelings-selector .pa-feeling-btn').forEach(b => {
      b.classList.toggle('active', !!feeling && b.dataset.feeling === feeling);
    });

    // 2. Profile & Preferences in Settings
    if (state.profile) {
      const setVal = (id, v) => { const el = document.getElementById(id); if (el) el.value = v || ''; };
      const setChk = (id, v) => { const el = document.getElementById(id); if (el) el.checked = v === 1; };
      setVal('settings-input-birthday', state.profile.Birthday);
      setVal('settings-input-location', state.profile.Location);
      setVal('settings-input-bio', state.profile.Bio);
      setChk('pref-morning', state.profile.MorningCheckIn);
      setChk('pref-evening', state.profile.EveningWindDown);
      setChk('pref-weekly', state.profile.WeeklySummary);
      setChk('pref-patterns', state.profile.ConnectPatterns);
    }

    // 3. Hydrate all dynamic charts, bars, donuts, tasks, habits, goals, experiments
    if (window.PulseEnhance && window.PulseEnhance.hydrateAll) {
      window.PulseEnhance.hydrateAll(state);
    }

    // 4. Hydrate Mochi Chat strictly from DB for this user
    if (chatMessages) {
      chatMessages.innerHTML = '';
      if (Array.isArray(state.chat) && state.chat.length > 0) {
        state.chat.forEach(m => {
          appendChatMessage(m.Sender, m.MessageText, m.TimeLabel);
        });
      } else {
        const firstName = ((window.__INITIAL_USER__ || 'Friend').trim().split(' ')[0]) || 'Friend';
        appendChatMessage('assistant', `Hi ${escapeHtml(firstName)}! 🐾 Your private companion space is ready whenever you want to reflect or plan a gentle next step.`, 'Now');
      }
    }
  }

  function updateMetricCardsFromReports() {
    const m = (workspaceState && workspaceState.metrics) || null;
    const setTxt = (id, v) => { const el = document.getElementById(id); if (el) el.textContent = v; };
    if (!m) {
      setTxt('metric-checkins', '0 of 7');
      setTxt('metric-checkins-sub', 'No check-ins yet');
      setTxt('metric-energy', '0.0 / 10');
      setTxt('metric-energy-sub', 'No check-ins yet');
      setTxt('metric-patterns', '0');
      setTxt('metric-patterns-sub', 'Appears as you log reports');
      setTxt('metric-experiments', '0');
      setTxt('metric-experiments-sub', 'Start when you feel ready');
      return;
    }
    setTxt('metric-checkins', `${m.checkInsThisWeek} of ${m.weeklyTarget}`);
    setTxt('metric-checkins-sub', m.checkInsThisWeek > 0 ? 'Showing up is progress' : 'No check-ins yet');
    setTxt('metric-energy', m.averageEnergy || '0.0 / 10');
    setTxt('metric-energy-sub', m.energyTrend || 'No check-ins yet');
    setTxt('metric-patterns', String(m.newPatternsCount || 0));
    setTxt('metric-patterns-sub', m.patternsSub || 'Appears as you log reports');
    setTxt('metric-experiments', String(m.activeExperimentsCount || 0));
    setTxt('metric-experiments-sub', m.experimentsSub || 'Start when you feel ready');
  }

  function renderDashboardMoments() {
    const dashMoments = document.getElementById('pa-dash-moments');
    if (!dashMoments) return;

    if (!reportsData || reportsData.length === 0) {
      dashMoments.innerHTML = `<div class="pe-empty-inline">No activity yet. Your data will appear here once you start using the application.</div>`;
      return;
    }

    const top3 = reportsData.slice(0, 3);
    dashMoments.innerHTML = top3.map(r => `
      <div class="pa-moment-item accent-${escapeHtml(r.domain || 'health')}">
        <div class="pa-moment-info">
          <div class="pa-moment-title">${escapeHtml(r.title)}</div>
          <div class="pa-moment-meta">${escapeHtml(r.category || 'Health and wellbeing')} · ${escapeHtml(r.time || 'Morning check-in')}</div>
        </div>
        <a class="pa-moment-pill" href="#problem/${escapeHtml(r.id)}">${escapeHtml(r.tag || r.feeling || 'View')} ↗</a>
      </div>
    `).join('');
  }

  function escapeHtml(str) {
    return String(str || '').replace(/[&<>"']/g, ch => ({
      '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    })[ch]);
  }

  /* ---------- Routing & Authorization Enforcement ---------- */
  const ROUTES = [
    'dashboard', 'my-pulse', 'reports', 'problems', 'insights',
    'companion', 'experiments', 'health', 'finance', 'study',
    'mind', 'everyday', 'detail', 'settings', 'about'
  ];

  const BREADCRUMBS = {
    'dashboard': 'Overview',
    'my-pulse': 'Overview',
    'health': 'Health and wellbeing',
    'mind': 'Mind and feelings',
    'reports': 'My reports',
    'problems': 'My reports',
    'insights': 'Insights',
    'companion': 'AI companion',
    'experiments': 'Experiments',
    'finance': 'Money and finance',
    'study': 'Study and productivity',
    'everyday': 'Everyday life',
    'detail': 'Report details',
    'settings': 'Settings and preferences',
    'about': 'About you'
  };

  async function updateRoute() {
    let hash = location.hash.replace(/^#/, '').toLowerCase();

    let detailId = null;
    if (hash.startsWith('problem/')) {
      detailId = hash.replace('problem/', '');
      hash = 'detail';
    }

    const isAppRoute = ROUTES.includes(hash) || hash.startsWith('problem/');
    const landingMain = document.querySelector('main:not(.pa-content)');

    if (!isAppRoute) {
      document.body.classList.remove('app-open');
      if (landingMain && hash !== 'login' && hash !== 'signup') {
        landingMain.style.display = '';
      }
      return;
    }

    // Strict Authorization Check: Do not allow unauthenticated users into the dashboard
    if (!window.__PULSE_AUTH__) {
      try {
        const res = await fetch('/Account/CurrentUser', { credentials: 'same-origin' });
        const data = await res.json();
        if (data && data.isAuthenticated && data.user) {
          window.__PULSE_AUTH__ = true;
          window.__INITIAL_USER__ = data.user.name || 'Friend';
          window.__INITIAL_EMAIL__ = data.user.email || '';
        }
      } catch (e) {}
    }

    if (!window.__PULSE_AUTH__) {
      document.body.classList.remove('app-open');
      location.hash = '#login';
      const loginToast = document.querySelector('#pulse-login .auth-toast');
      if (loginToast) {
        loginToast.textContent = 'Please log in with a registered account to enter your workspace.';
        loginToast.classList.add('show', 'is-error');
      }
      return;
    }

    document.body.classList.add('app-open');
    if (landingMain) landingMain.style.display = 'none';
    document.querySelectorAll('.auth-view').forEach(v => v.classList.remove('is-active'));
    document.body.classList.remove('auth-open');

    let activeRoute = hash || 'dashboard';
    if (activeRoute === 'about') {
      activeRoute = 'settings';
      switchSettingsTab('about');
    } else if (activeRoute === 'settings') {
      switchSettingsTab('about');
    }
    if (activeRoute === 'my-pulse') activeRoute = 'dashboard';
    if (activeRoute === 'problems') activeRoute = 'reports';

    document.querySelectorAll('.pa-nav-item, .pa-side-settings').forEach(link => {
      const target = link.dataset.route;
      const isMatch = (target === activeRoute) ||
                      (target === 'reports' && activeRoute === 'detail') ||
                      (target === 'settings' && (activeRoute === 'settings' || activeRoute === 'about'));
      link.classList.toggle('active', isMatch);
    });

    document.querySelectorAll('.pa-view').forEach(view => view.classList.remove('active'));
    const targetView = document.getElementById('view-' + activeRoute) || document.getElementById('view-dashboard');
    if (targetView) targetView.classList.add('active');

    const crumbEl = document.getElementById('pa-current-crumb');
    if (crumbEl) crumbEl.textContent = BREADCRUMBS[activeRoute] || 'Overview';

    if (!workspaceState) {
      await syncWorkspaceFromServer();
      await connectSignalR();
    }

    if (activeRoute === 'dashboard') {
      renderDashChart();
    } else if (activeRoute === 'health') {
      renderSleepChart();
    } else if (activeRoute === 'reports') {
      renderReportsList();
    } else if (activeRoute === 'detail' && detailId) {
      renderDetailView(detailId);
    }

    window.scrollTo({ top: 0, behavior: 'instant' });
  }

  window.addEventListener('hashchange', updateRoute);

  /* ---------- User Profile Handling (Real FullName, NEVER stripped email) ---------- */
  function syncUserProfile() {
    let savedUser = (window.__INITIAL_USER__ && window.__INITIAL_USER__.trim()) || 'Friend';
    if (savedUser.includes('@')) savedUser = 'Friend';
    const savedEmail = window.__INITIAL_EMAIL__ || '';

    const initials = savedUser.split(' ').filter(Boolean).map(w => w[0]).join('').toUpperCase().slice(0, 2) || 'F';

    const setTxt = (id, v) => { const el = document.getElementById(id); if (el) el.textContent = v; };
    const setVal = (id, v) => { const el = document.getElementById(id); if (el) el.value = v; };

    setTxt('pa-user-display-name', savedUser);
    setTxt('pa-dropdown-user-name', savedUser);
    setTxt('pa-dropdown-user-email', savedEmail);
    setTxt('pa-avatar-initials', initials);
    setTxt('greeting-name', savedUser);
    setTxt('settings-display-name', savedUser);
    setTxt('settings-display-email', savedEmail);
    setTxt('settings-account-email', savedEmail);
    setTxt('settings-avatar', initials);
    setVal('settings-input-name', savedUser);
    setVal('settings-input-email', savedEmail);
  }

  /* ---------- Smooth SVG Bézier Line Chart: My Pulse (100% DB-Driven) ---------- */
  function renderDashChart() {
    const container = document.getElementById('pulse-dash-chart');
    if (!container) return;

    const week = (workspaceState && Array.isArray(workspaceState.checkIns)) ? workspaceState.checkIns.slice(-7) : [];
    if (week.length === 0) {
      container.innerHTML = `<div class="pe-empty-inline" style="margin-top:24px;padding:42px 20px">No activity yet. Your data will appear here once you start using the application.</div>`;
      return;
    }

    const width = 680, height = 210;
    const pad = { top: 20, right: 25, bottom: 30, left: 35 };

    const days = week.map(c => {
      const parts = String(c.CheckInDate || '').split('-');
      const d = parts.length === 3 ? new Date(Number(parts[0]), Number(parts[1]) - 1, Number(parts[2])) : new Date();
      return d.toLocaleDateString(undefined, { weekday: 'short', day: 'numeric' });
    });
    const energy = week.map(c => Number(c.EnergyScore || 0));
    const focus  = week.map(c => Number(c.FocusScore || 0));

    const getX = i => days.length === 1 ? (width / 2) : pad.left + (i / (days.length - 1)) * (width - pad.left - pad.right);
    const getY = val => height - pad.bottom - ((Math.max(0, Math.min(10, val)) - 0) / 10) * (height - pad.top - pad.bottom);

    function createSmoothPath(points) {
      if (points.length < 2) return '';
      let d = `M ${points[0][0]},${points[0][1]}`;
      for (let i = 0; i < points.length - 1; i++) {
        const p0 = points[i === 0 ? 0 : i - 1];
        const p1 = points[i];
        const p2 = points[i + 1];
        const p3 = points[i + 2 < points.length ? i + 2 : i + 1];
        const cp1x = p1[0] + (p2[0] - p0[0]) / 6;
        const cp1y = p1[1] + (p2[1] - p0[1]) / 6;
        const cp2x = p2[0] - (p3[0] - p1[0]) / 6;
        const cp2y = p2[1] - (p3[1] - p1[1]) / 6;
        d += ` C ${cp1x.toFixed(1)},${cp1y.toFixed(1)} ${cp2x.toFixed(1)},${cp2y.toFixed(1)} ${p2[0].toFixed(1)},${p2[1].toFixed(1)}`;
      }
      return d;
    }

    const energyPts = energy.map((v, i) => [getX(i), getY(v)]);
    const focusPts = focus.map((v, i) => [getX(i), getY(v)]);
    const energyPath = createSmoothPath(energyPts);
    const focusPath = createSmoothPath(focusPts);
    const energyArea = energyPts.length >= 2
      ? `${energyPath} L ${getX(days.length - 1)},${height - pad.bottom} L ${getX(0)},${height - pad.bottom} Z`
      : '';

    const gridSvg = [10, 8, 6, 4, 2].map(lvl => {
      const y = getY(lvl);
      return `<line x1="${pad.left}" y1="${y}" x2="${width - pad.right}" y2="${y}" stroke="#f0e9e0" stroke-dasharray="3,4" stroke-width="1"/>
              <text x="${pad.left - 8}" y="${y + 4}" fill="#9c8e84" font-size="11" font-family="'DM Sans', sans-serif" text-anchor="end">${lvl}</text>`;
    }).join('');

    const labelsSvg = days.map((d, i) => `<text x="${getX(i)}" y="${height - 8}" fill="#8d7e75" font-size="11.5" font-weight="500" font-family="'DM Sans', sans-serif" text-anchor="middle">${d}</text>`).join('');
    const energyDots = energyPts.map((p, i) => `<circle cx="${p[0]}" cy="${p[1]}" r="4" fill="#ffffff" stroke="#b83e60" stroke-width="2.5" class="pa-chart-point" data-label="${days[i]}" data-val="Energy: ${energy[i]} / 10" style="cursor:pointer;transition:transform 0.15s ease"/>`).join('');
    const focusDots = focusPts.map((p, i) => `<circle cx="${p[0]}" cy="${p[1]}" r="4" fill="#ffffff" stroke="#75529f" stroke-width="2.5" class="pa-chart-point" data-label="${days[i]}" data-val="Focus: ${focus[i]} / 10" style="cursor:pointer;transition:transform 0.15s ease"/>`).join('');

    container.innerHTML = `
      <svg viewBox="0 0 ${width} ${height}" preserveAspectRatio="none">
        <defs>
          <linearGradient id="energyGradient" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color="#b83e60" stop-opacity="0.18"/>
            <stop offset="100%" stop-color="#b83e60" stop-opacity="0.01"/>
          </linearGradient>
        </defs>
        ${gridSvg}
        ${energyArea ? `<path d="${energyArea}" fill="url(#energyGradient)"/>` : ''}
        ${energyPath ? `<path d="${energyPath}" fill="none" stroke="#b83e60" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/>` : ''}
        ${focusPath ? `<path d="${focusPath}" fill="none" stroke="#75529f" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"/>` : ''}
        ${energyDots}
        ${focusDots}
        ${labelsSvg}
      </svg>`;
    bindChartTooltips(container);
  }

  /* ---------- Smooth SVG Line Chart: Health Sleep (100% DB-Driven) ---------- */
  function renderSleepChart() {
    const container = document.getElementById('pulse-sleep-chart');
    if (!container) return;

    const week = (workspaceState && Array.isArray(workspaceState.checkIns)) ? workspaceState.checkIns.slice(-7) : [];
    if (week.length === 0) {
      container.innerHTML = `<div class="pe-empty-inline" style="margin-top:24px;padding:42px 20px">No activity yet. Sleep logs will appear here once you start recording check-ins.</div>`;
      return;
    }

    const width = 680, height = 210;
    const pad = { top: 20, right: 25, bottom: 30, left: 35 };
    const days = week.map(c => {
      const parts = String(c.CheckInDate || '').split('-');
      const d = parts.length === 3 ? new Date(Number(parts[0]), Number(parts[1]) - 1, Number(parts[2])) : new Date();
      return d.toLocaleDateString(undefined, { weekday: 'short', day: 'numeric' });
    });
    const sleep = week.map(c => Number(c.SleepHours || 0));

    const getX = i => days.length === 1 ? (width / 2) : pad.left + (i / (days.length - 1)) * (width - pad.left - pad.right);
    const getY = val => height - pad.bottom - ((Math.max(4, Math.min(10, val)) - 4) / 6) * (height - pad.top - pad.bottom);

    function createSmoothPath(points) {
      if (points.length < 2) return '';
      let d = `M ${points[0][0]},${points[0][1]}`;
      for (let i = 0; i < points.length - 1; i++) {
        const p0 = points[i === 0 ? 0 : i - 1];
        const p1 = points[i];
        const p2 = points[i + 1];
        const p3 = points[i + 2 < points.length ? i + 2 : i + 1];
        const cp1x = p1[0] + (p2[0] - p0[0]) / 6;
        const cp1y = p1[1] + (p2[1] - p0[1]) / 6;
        const cp2x = p2[0] - (p3[0] - p1[0]) / 6;
        const cp2y = p2[1] - (p3[1] - p1[1]) / 6;
        d += ` C ${cp1x.toFixed(1)},${cp1y.toFixed(1)} ${cp2x.toFixed(1)},${cp2y.toFixed(1)} ${p2[0].toFixed(1)},${p2[1].toFixed(1)}`;
      }
      return d;
    }

    const sleepPts = sleep.map((v, i) => [getX(i), getY(v)]);
    const sleepPath = createSmoothPath(sleepPts);
    const sleepArea = sleepPts.length >= 2
      ? `${sleepPath} L ${getX(days.length - 1)},${height - pad.bottom} L ${getX(0)},${height - pad.bottom} Z`
      : '';
    const goalY = getY(7.0);

    const gridSvg = [10, 8, 6, 4].map(lvl => {
      const y = getY(lvl);
      return `<line x1="${pad.left}" y1="${y}" x2="${width - pad.right}" y2="${y}" stroke="#f0e9e0" stroke-dasharray="3,4" stroke-width="1"/>
              <text x="${pad.left - 8}" y="${y + 4}" fill="#9c8e84" font-size="11" font-family="'DM Sans', sans-serif" text-anchor="end">${lvl}h</text>`;
    }).join('');
    const labelsSvg = days.map((d, i) => `<text x="${getX(i)}" y="${height - 8}" fill="#8d7e75" font-size="11.5" font-weight="500" font-family="'DM Sans', sans-serif" text-anchor="middle">${d}</text>`).join('');
    const sleepDots = sleepPts.map((p, i) => `<circle cx="${p[0]}" cy="${p[1]}" r="4.5" fill="#ffffff" stroke="#b83e60" stroke-width="2.5" class="pa-chart-point" data-label="${days[i]}" data-val="${sleep[i]} hrs asleep" style="cursor:pointer;transition:transform 0.15s ease"/>`).join('');

    container.innerHTML = `
      <svg viewBox="0 0 ${width} ${height}" preserveAspectRatio="none">
        <defs>
          <linearGradient id="sleepGradient" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color="#b83e60" stop-opacity="0.18"/>
            <stop offset="100%" stop-color="#b83e60" stop-opacity="0.01"/>
          </linearGradient>
        </defs>
        ${gridSvg}
        <line x1="${pad.left}" y1="${goalY}" x2="${width - pad.right}" y2="${goalY}" stroke="#257948" stroke-dasharray="4,4" stroke-width="1.5" stroke-opacity="0.6"/>
        <text x="${width - pad.right}" y="${goalY - 6}" fill="#257948" font-size="10.5" font-weight="600" text-anchor="end">7h Goal</text>
        ${sleepArea ? `<path d="${sleepArea}" fill="url(#sleepGradient)"/>` : ''}
        ${sleepPath ? `<path d="${sleepPath}" fill="none" stroke="#b83e60" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/>` : ''}
        ${sleepDots}
        ${labelsSvg}
      </svg>`;
    bindChartTooltips(container);
  }

  function bindChartTooltips(container) {
    const tooltip = document.getElementById('pa-tooltip');
    if (!tooltip) return;
    container.querySelectorAll('.pa-chart-point').forEach(point => {
      point.addEventListener('mouseenter', () => {
        const rect = point.getBoundingClientRect();
        tooltip.textContent = point.dataset.val;
        tooltip.style.left = `${rect.left + rect.width / 2}px`;
        tooltip.style.top = `${rect.top}px`;
        tooltip.classList.add('show');
        point.setAttribute('r', '6.5');
      });
      point.addEventListener('mouseleave', () => {
        tooltip.classList.remove('show');
        point.setAttribute('r', '4');
      });
    });
  }

  /* ---------- Feelings Selector (Persisted to DB + Session + SignalR) ---------- */
  const feelingButtons = document.querySelectorAll('#pa-feelings-selector .pa-feeling-btn');
  feelingButtons.forEach(btn => {
    btn.addEventListener('click', async () => {
      feelingButtons.forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      const feeling = btn.dataset.feeling;
      try {
        await fetch('/Workspace/Feeling', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ feeling })
        });
        await syncWorkspaceFromServer();
      } catch (e) {}
      showToast(`Logged feeling: ${feeling} ✨`);
    });
  });

  /* ---------- Streak Toggle (Persisted to DB + SignalR) ---------- */
  const streakDay5 = document.getElementById('streak-day-5');
  const streakCaption = document.getElementById('streak-caption');
  if (streakDay5 && streakCaption) {
    streakDay5.addEventListener('click', async () => {
      const done = streakDay5.classList.contains('active');
      streakDay5.classList.toggle('active', !done);
      streakDay5.classList.toggle('done', done);
      streakDay5.textContent = done ? '✓' : '5';
      streakCaption.textContent = done ? 'Day 5 checked in! Great work ✨' : 'Day 5 of 7 · Check in tonight →';
      try {
        await fetch('/Workspace/Streak', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ done })
        });
      } catch (e) {}
      if (done) showToast('Habit checked in for tonight! 🌙');
    });
  }

  /* ---------- 2-Minute Pause (Mind view) ---------- */
  const pauseBtn = document.getElementById('pause-btn');
  if (pauseBtn) {
    pauseBtn.addEventListener('click', () => {
      pauseBtn.textContent = 'Breathe in... 4s';
      showToast('Starting a gentle 2-minute pause. Deep breath in...');
      setTimeout(() => { if (pauseBtn) pauseBtn.textContent = 'Breathe out slowly...'; }, 4000);
      setTimeout(() => { if (pauseBtn) pauseBtn.textContent = 'Start a 2-minute pause'; }, 9000);
    });
  }

  /* ---------- Reports Registry List Rendering & Filter ---------- */
  function renderReportsList() {
    const container = document.getElementById('pa-reports-container');
    if (!container) return;

    const activeFilterBtn = document.querySelector('#reports-category-filter .pa-subnav-pill.active');
    const filterCat = activeFilterBtn ? activeFilterBtn.dataset.cat : 'all';
    const searchQuery = (document.getElementById('pa-global-search')?.value || '').toLowerCase();

    const list = reportsData.filter(r => {
      const matchCat = (filterCat === 'all' || (r.domain || r.cat) === filterCat);
      const matchQuery = !searchQuery || (r.title + ' ' + r.desc).toLowerCase().includes(searchQuery);
      return matchCat && matchQuery;
    });

    if (!list.length) {
      container.innerHTML = `
        <div style="grid-column:1/-1;background:#ffffff;border:1px solid var(--p-card-border);border-radius:18px;padding:40px;text-align:center;color:var(--p-ink-muted)">
          No reports match your filters. <button type="button" class="pa-subnav-pill" style="margin-left:8px" onclick="document.getElementById('open-add-report-btn').click()">Add your first report</button>
        </div>`;
      return;
    }

    container.innerHTML = list.map(item => `
      <a href="#problem/${escapeHtml(item.id)}" class="pa-report-card">
        <div>
          <div class="pa-report-top">
            <span class="pa-insight-chip" style="background:var(--p-canvas);border-color:var(--p-card-border);color:var(--p-ink-soft)">${escapeHtml(item.category || 'Health and wellbeing')}</span>
            <span style="font-size:12px;font-weight:600;color:var(--p-berry)">Score ${item.score || 8}/10</span>
          </div>
          <div class="pa-report-title">${escapeHtml(item.title)}</div>
          <div class="pa-report-desc">${escapeHtml(item.desc)}</div>
        </div>
        <div class="pa-report-foot">
          <span>${escapeHtml(item.date || item.created)}</span>
          <span style="color:var(--p-berry);font-weight:600">View details →</span>
        </div>
      </a>
    `).join('');
  }

  const filterPills = document.querySelectorAll('#reports-category-filter .pa-subnav-pill');
  filterPills.forEach(pill => {
    pill.addEventListener('click', () => {
      filterPills.forEach(p => p.classList.remove('active'));
      pill.classList.add('active');
      renderReportsList();
    });
  });

  const searchInput = document.getElementById('pa-global-search');
  if (searchInput) {
    searchInput.addEventListener('input', () => renderReportsList());
  }

  /* ---------- Problem / Report Detail View ---------- */
  async function renderDetailView(id) {
    const box = document.getElementById('detail-content-box');
    if (!box) return;

    let item = reportsData.find(r => r.id === id);
    if (!item) {
      try {
        const res = await fetch('/Problems/GetById?id=' + encodeURIComponent(id));
        if (res.ok) item = await res.json();
      } catch (e) {}
    }
    if (!item) item = reportsData[0];

    if (!item) {
      box.innerHTML = `<div class="pa-card">Report could not be found. <a href="#reports">Back to reports</a></div>`;
      return;
    }

    const occList = Array.isArray(item.occ) && item.occ.length > 0
      ? item.occ.map(o => `<div class="pa-moment-item"><div class="pa-moment-info"><div class="pa-moment-title">${escapeHtml(o.n || 'Logged occurrence')}</div><div class="pa-moment-meta">${escapeHtml(o.d)} · Self check-in</div></div></div>`).join('')
      : `<div class="pa-moment-item"><div class="pa-moment-info"><div class="pa-moment-title">Initial report logged</div><div class="pa-moment-meta">${escapeHtml(item.date || item.created)} · Self check-in</div></div></div>`;

    box.innerHTML = `
      <div class="pa-card" style="margin-bottom:20px">
        <div style="display:flex;justify-content:space-between;align-items:flex-start;flex-wrap:wrap;gap:12px;margin-bottom:14px">
          <div>
            <div style="display:flex;gap:8px;margin-bottom:8px">
              <span class="pa-insight-chip">${escapeHtml(item.category)}</span>
              <span class="pa-insight-chip" style="background:#fcecee;border-color:#f7d5dd;color:#a63a53">Feeling: ${escapeHtml(item.feeling || 'Good')}</span>
            </div>
            <h2 class="pa-page-title" style="font-size:28px;margin-bottom:6px">${escapeHtml(item.title)}</h2>
            <p style="color:var(--p-ink-soft);font-size:14px;margin:0">${escapeHtml(item.date || item.created)} · ${escapeHtml(item.time || 'Morning check-in')}</p>
          </div>
          <div style="display:flex;gap:10px">
            <button type="button" class="pa-btn-cancel" id="detail-delete-btn" style="color:#b83e60;border-color:#f7d5dd">Delete</button>
          </div>
        </div>
        <p style="font-size:15px;line-height:1.6;color:var(--p-ink);background:var(--p-canvas);border:1px solid var(--p-card-border);border-radius:14px;padding:18px">
          ${escapeHtml(item.desc)}
        </p>
      </div>

      <div class="pa-row-2col">
        <div class="pa-card">
          <h3 class="pa-card-title" style="font-size:18px;margin-bottom:12px">Log an occurrence or update</h3>
          <form id="detail-log-form" style="display:flex;gap:10px;margin-bottom:18px">
            <input type="text" class="pa-input" id="detail-note-input" placeholder="Add an observation or recurrence note..." required>
            <button type="submit" class="pa-btn-submit" style="white-space:nowrap">+ Log</button>
          </form>
          <div id="detail-history-list" class="pa-moments-list">
            ${occList}
          </div>
        </div>

        <div class="pa-card-insight">
          <div class="pa-insight-kicker">✦ Assistant Observation</div>
          <h3 class="pa-insight-heading">Noticing patterns</h3>
          <p class="pa-insight-body">Based on your logs in ${escapeHtml(item.category)}, keeping consistent track of your evening routines has shown positive returns in morning focus.</p>
        </div>
      </div>`;

    const delBtn = document.getElementById('detail-delete-btn');
    if (delBtn) {
      delBtn.addEventListener('click', async () => {
        if (!confirm('Delete this report?')) return;
        try {
          const res = await fetch('/Problems/Delete?id=' + encodeURIComponent(item.id), { method: 'POST' });
          if (res.ok) {
            reportsData = reportsData.filter(r => r.id !== item.id);
            renderDashboardMoments();
            updateMetricCardsFromReports();
            showToast('Report deleted');
            location.hash = '#reports';
          }
        } catch (e) {}
      });
    }

    const logForm = document.getElementById('detail-log-form');
    if (logForm) {
      logForm.addEventListener('submit', async e => {
        e.preventDefault();
        const input = document.getElementById('detail-note-input');
        if (!input || !input.value.trim()) return;
        const note = input.value.trim();
        const todayStr = new Date().toISOString().split('T')[0];

        try {
          const res = await fetch('/Problems/AddOccurrence', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ problemId: item.id, date: todayStr, note })
          });
          if (res.ok) {
            if (!Array.isArray(item.occ)) item.occ = [];
            item.occ.unshift({ d: todayStr, n: note });
            const historyList = document.getElementById('detail-history-list');
            if (historyList) {
              const newRow = document.createElement('div');
              newRow.className = 'pa-moment-item';
              newRow.innerHTML = `<div class="pa-moment-info"><div class="pa-moment-title">${escapeHtml(note)}</div><div class="pa-moment-meta">Just now · Recurrence log</div></div>`;
              historyList.prepend(newRow);
            }
            input.value = '';
            showToast('Occurrence logged successfully ♡');
          }
        } catch (e) {}
      });
    }
  }

  /* ---------- Modal Dialog: Add a Report (Persisted via ADO.NET + SignalR + Cache Invalidation) ---------- */
  const modal = document.getElementById('add-report-modal');
  const openModalBtn = document.getElementById('open-add-report-btn');
  const closeModalBtn = document.getElementById('close-modal-btn');
  const cancelModalBtn = document.getElementById('cancel-modal-btn');
  const modalForm = document.getElementById('pa-modal-form');
  const scoreSlider = document.getElementById('report-score-input');
  const scoreDisplay = document.getElementById('score-display-val');

  if (scoreSlider && scoreDisplay) {
    scoreSlider.addEventListener('input', () => {
      scoreDisplay.textContent = `${scoreSlider.value} / 10`;
    });
  }

  let selectedDomain = 'health';
  const domainButtons = document.querySelectorAll('#modal-domain-grid .pa-domain-btn');
  domainButtons.forEach(btn => {
    btn.addEventListener('click', () => {
      domainButtons.forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      selectedDomain = btn.dataset.domain;
    });
  });

  let selectedFeel = 'Good';
  const modalFeelBtns = document.querySelectorAll('#modal-feelings-selector .pa-feeling-btn');
  modalFeelBtns.forEach(btn => {
    btn.addEventListener('click', () => {
      modalFeelBtns.forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      selectedFeel = btn.dataset.feel;
    });
  });

  function openModal() { if (modal) modal.classList.add('open'); }
  function closeModal() { if (modal) modal.classList.remove('open'); }

  if (openModalBtn) openModalBtn.addEventListener('click', openModal);
  if (closeModalBtn) closeModalBtn.addEventListener('click', closeModal);
  if (cancelModalBtn) cancelModalBtn.addEventListener('click', closeModal);
  if (modal) modal.addEventListener('click', e => { if (e.target === modal) closeModal(); });

  const writeReflectionLink = document.getElementById('write-reflection-link');
  if (writeReflectionLink) {
    writeReflectionLink.addEventListener('click', () => {
      domainButtons.forEach(b => b.classList.toggle('active', b.dataset.domain === 'mind'));
      selectedDomain = 'mind';
      openModal();
    });
  }

  if (modalForm) {
    modalForm.addEventListener('submit', async e => {
      e.preventDefault();
      const titleInput = document.getElementById('report-title-input');
      const descInput = document.getElementById('report-desc-input');

      const domainNames = {
        'health': 'Health and wellbeing',
        'mind': 'Mind and feelings',
        'study': 'Study and productivity',
        'finance': 'Money and finance',
        'everyday': 'Everyday life'
      };

      const timeStr = new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
      const dateStr = new Date().toISOString().split('T')[0];
      const payload = {
        title: titleInput.value.trim(),
        desc: descInput.value.trim() || 'Logged moment from quick report form.',
        domain: selectedDomain,
        cat: selectedDomain,
        category: domainNames[selectedDomain] || 'Health and wellbeing',
        feeling: selectedFeel,
        score: parseInt(scoreSlider.value, 10),
        time: timeStr,
        tag: selectedFeel,
        created: dateStr
      };

      try {
        const res = await fetch('/Problems/Create', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload)
        });
        const result = await res.json();
        if (result && result.success) {
          reportsData.unshift({
            id: result.id,
            ...payload,
            date: dateStr,
            occ: [{ d: dateStr, n: 'Initial report logged' }]
          });
          renderDashboardMoments();
          updateMetricCardsFromReports();
          titleInput.value = '';
          descInput.value = '';
          closeModal();
          showToast(result.message || 'Report saved to your workspace ✨');
          if (location.hash === '#reports' || location.hash === '#problems') {
            renderReportsList();
          }
        }
      } catch (err) {
        showToast('Could not save report. Please try again.');
      }
    });
  }

  /* ---------- Interactive Companion Chat (Mochi backed by SQLite + Session) ---------- */
  const chatMessages = document.getElementById('companion-chat-messages');
  const chatForm = document.getElementById('companion-chat-form');
  const chatInput = document.getElementById('companion-chat-input');
  const catAvatarUrl = '/assets/mochi-avatar.png';

  function appendChatMessage(sender, text, customTime) {
    if (!chatMessages) return;
    const row = document.createElement('div');
    row.className = `pa-chat-bubble-row ${sender}`;
    const timeStr = customTime || new Date().toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });

    if (sender === 'assistant') {
      row.innerHTML = `
        <div class="pa-cat-avatar-wrap" style="width:32px;height:32px">
          <img src="${catAvatarUrl}" alt="Mochi" class="pa-cat-avatar-img">
        </div>
        <div>
          <div class="pa-chat-bubble">${text}</div>
          <div class="pa-chat-bubble-time">${escapeHtml(timeStr)}</div>
        </div>`;
    } else {
      row.innerHTML = `
        <div>
          <div class="pa-chat-bubble">${escapeHtml(text)}</div>
          <div class="pa-chat-bubble-time">${escapeHtml(timeStr)}</div>
        </div>`;
    }
    chatMessages.appendChild(row);
    chatMessages.scrollTop = chatMessages.scrollHeight;
  }

  if (chatForm && chatInput) {
    chatForm.addEventListener('submit', async e => {
      e.preventDefault();
      const text = chatInput.value.trim();
      if (!text) return;
      appendChatMessage('user', text);
      chatInput.value = '';

      const typingRow = document.createElement('div');
      typingRow.className = 'pa-chat-bubble-row assistant';
      typingRow.id = 'companion-typing';
      typingRow.innerHTML = `
        <div class="pa-cat-avatar-wrap" style="width:32px;height:32px">
          <img src="${catAvatarUrl}" alt="Mochi" class="pa-cat-avatar-img">
        </div>
        <div>
          <div class="pa-chat-bubble" style="font-style:italic;color:var(--p-ink-soft);font-size:12.5px">Mochi is typing…</div>
        </div>`;
      chatMessages.appendChild(typingRow);
      chatMessages.scrollTop = chatMessages.scrollHeight;

      try {
        const res = await fetch('/Workspace/Chat', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ message: text })
        });
        const data = await res.json();
        const typingEl = document.getElementById('companion-typing');
        if (typingEl) typingEl.remove();
        if (data && data.reply) {
          appendChatMessage('assistant', data.reply, data.time);
        }
      } catch (err) {
        const typingEl = document.getElementById('companion-typing');
        if (typingEl) typingEl.remove();
      }
    });
  }

  document.querySelectorAll('.pa-chat-chip').forEach(chip => {
    chip.addEventListener('click', () => {
      const prompt = chip.dataset.prompt;
      if (prompt && chatInput) {
        chatInput.value = prompt;
        chatForm.dispatchEvent(new Event('submit'));
      }
    });
  });

  const resetChatBtn = document.getElementById('clear-companion-chat-btn');
  if (resetChatBtn) {
    resetChatBtn.addEventListener('click', async () => {
      try {
        const res = await fetch('/Workspace/ClearChat', { method: 'POST' });
        const data = await res.json();
        if (chatMessages) {
          chatMessages.innerHTML = '';
          appendChatMessage('assistant', (data && data.message && data.message.MessageText) || "Fresh start! What's on your mind today?", 'Just now');
        }
      } catch (e) {}
    });
  }

  /* ---------- Settings Tabs & Profile Persistence ---------- */
  function switchSettingsTab(tabId) {
    document.querySelectorAll('.pa-settings-tab').forEach(tab => {
      tab.classList.toggle('active', tab.dataset.settingsTab === tabId);
    });
    document.querySelectorAll('.pa-settings-panel').forEach(panel => {
      panel.classList.toggle('active', panel.id === `settings-panel-${tabId}`);
    });
  }

  document.querySelectorAll('.pa-settings-tab').forEach(tab => {
    tab.addEventListener('click', () => switchSettingsTab(tab.dataset.settingsTab));
  });

  const saveProfileBtn = document.getElementById('save-profile-btn');
  if (saveProfileBtn) {
    saveProfileBtn.addEventListener('click', async () => {
      const payload = {
        name: (document.getElementById('settings-input-name')?.value || '').trim(),
        email: (document.getElementById('settings-input-email')?.value || '').trim(),
        birthday: (document.getElementById('settings-input-birthday')?.value || '').trim(),
        location: (document.getElementById('settings-input-location')?.value || '').trim(),
        bio: (document.getElementById('settings-input-bio')?.value || '').trim()
      };
      try {
        const res = await fetch('/Workspace/UpdateProfile', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload)
        });
        const data = await res.json();
        if (data && data.success && data.user) {
          window.__INITIAL_USER__ = data.user.name;
          window.__INITIAL_EMAIL__ = data.user.email;
          syncUserProfile();
          const label = saveProfileBtn.textContent;
          saveProfileBtn.textContent = 'Saved ✓';
          setTimeout(() => { saveProfileBtn.textContent = label; }, 1600);
        }
      } catch (e) {}
    });
  }

  ['pref-morning', 'pref-evening', 'pref-weekly', 'pref-patterns'].forEach(id => {
    const el = document.getElementById(id);
    if (el) {
      el.addEventListener('change', async () => {
        try {
          await fetch('/Workspace/UpdatePreferences', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
              morningCheckIn: !!document.getElementById('pref-morning')?.checked,
              eveningWindDown: !!document.getElementById('pref-evening')?.checked,
              weeklySummary: !!document.getElementById('pref-weekly')?.checked,
              connectPatterns: !!document.getElementById('pref-patterns')?.checked
            })
          });
          showToast('Preferences saved ✓');
        } catch (e) {}
      });
    }
  });

  const expJsonBtn = document.getElementById('export-json-btn');
  if (expJsonBtn) {
    expJsonBtn.addEventListener('click', () => {
      window.location.href = '/Workspace/ExportData';
    });
  }

  /* ---------- User Dropdown & Logout Modal ---------- */
  const userWrap = document.getElementById('pa-user-wrap');
  const userProfileBtn = document.getElementById('pa-user-profile-btn');
  const userDropdown = document.getElementById('pa-user-dropdown');
  const logoutModal = document.getElementById('pa-logout-modal');
  const cancelLogoutBtn = document.getElementById('cancel-logout-btn');
  const confirmLogoutBtn = document.getElementById('confirm-logout-btn');

  if (userProfileBtn && userDropdown) {
    userProfileBtn.addEventListener('click', e => {
      e.stopPropagation();
      const isOpen = userDropdown.classList.contains('show');
      userDropdown.classList.toggle('show', !isOpen);
      if (userWrap) userWrap.classList.toggle('menu-open', !isOpen);
    });

    document.addEventListener('click', e => {
      if (userWrap && !userWrap.contains(e.target)) {
        userDropdown.classList.remove('show');
        userWrap.classList.remove('menu-open');
      }
    });
  }

  function openLogoutModal() {
    if (userDropdown) userDropdown.classList.remove('show');
    if (userWrap) userWrap.classList.remove('menu-open');
    if (logoutModal) logoutModal.classList.add('show');
  }
  function closeLogoutModal() {
    if (logoutModal) logoutModal.classList.remove('show');
  }

  if (cancelLogoutBtn) cancelLogoutBtn.addEventListener('click', closeLogoutModal);
  if (logoutModal) logoutModal.addEventListener('click', e => { if (e.target === logoutModal) closeLogoutModal(); });

  if (confirmLogoutBtn) {
    confirmLogoutBtn.addEventListener('click', async () => {
      try {
        await fetch('/Account/LogoutAjax', { method: 'POST' });
      } catch (e) {}
      window.__PULSE_AUTH__ = false;
      window.__INITIAL_USER__ = '';
      window.__INITIAL_EMAIL__ = '';
      workspaceState = null;
      reportsData = [];
      if (window.PulseEnhance && window.PulseEnhance.hydrateAll) {
        window.PulseEnhance.hydrateAll(null);
      }
      renderDashboardMoments();
      updateMetricCardsFromReports();
      renderDashChart();
      if (signalrConnection) {
        try { await signalrConnection.stop(); } catch (e) {}
      }
      closeLogoutModal();
      location.hash = '#login';
    });
  }

  const ddLogout = document.getElementById('pa-dd-logout');
  if (ddLogout) ddLogout.addEventListener('click', openLogoutModal);

  const settingsLogoutBtn = document.getElementById('settings-logout-btn');
  if (settingsLogoutBtn) settingsLogoutBtn.addEventListener('click', openLogoutModal);

  window.addEventListener('keydown', e => {
    if ((e.metaKey || e.ctrlKey) && e.key === 'k') {
      e.preventDefault();
      document.getElementById('pa-global-search')?.focus();
    }
  });

  window.PulseApp = {
    sync: syncWorkspaceFromServer,
    onAuthenticated: async () => {
      syncUserProfile();
      await syncWorkspaceFromServer();
      await connectSignalR();
    }
  };

  /* Initial Boot */
  syncUserProfile();
  if (window.__PULSE_AUTH__) {
    syncWorkspaceFromServer();
    connectSignalR();
  }
  updateRoute();
})();
