(function () {
  var C = {
    berry: '#c2476b', rose: '#f2b6c6', rose2: '#fbe3e9',
    lilac: '#9a7fd1', lilac2: '#e3d9f8', lilac3: '#c9b8ef',
    mint: '#5fae7f', mint2: '#cdeed9', mint3: '#9fd6b4',
    sky: '#5ea3d1', sky2: '#d5eaf8', sky3: '#a9d0ee',
    butter: '#e3b450', butter2: '#fbe7b0', butter3: '#f3d07e',
    peach: '#f0a07a'
  };
  function $(s, r) { return (r || document).querySelector(s); }
  function $$(s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); }
  function esc(s) { return String(s || '').replace(/[&<>"']/g, function (c) { return ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]; }); }
  function emptyHtml(msg) {
    return '<div class="pe-empty-inline">' + esc(msg || 'No activity yet. Your data will appear here once you start using the application.') + '</div>';
  }

  /* ---------- Tooltip ---------- */
  var tip = document.createElement('div');
  tip.className = 'pe-tip';
  document.body.appendChild(tip);
  document.addEventListener('mouseover', function (e) {
    var t = e.target.closest && e.target.closest('[data-tip]');
    var app = document.getElementById('pulse-app');
    if (!t || !app || !app.contains(t)) { tip.classList.remove('show'); return; }
    tip.innerHTML = t.getAttribute('data-tip') + (t.getAttribute('data-tip2') ? '<small>' + t.getAttribute('data-tip2') + '</small>' : '');
    var r = t.getBoundingClientRect();
    tip.style.left = (r.left + r.width / 2) + 'px';
    tip.style.top = r.top + 'px';
    tip.classList.add('show');
  });
  window.addEventListener('scroll', function () { tip.classList.remove('show'); }, true);

  function fmtShortDay(isoDate) {
    if (!isoDate) return '';
    var parts = String(isoDate).split('-');
    var dt = parts.length === 3 ? new Date(Number(parts[0]), Number(parts[1]) - 1, Number(parts[2])) : new Date(isoDate);
    if (isNaN(dt.getTime())) return isoDate;
    return dt.toLocaleDateString(undefined, { weekday: 'short' });
  }
  function fmtDayNum(isoDate) {
    if (!isoDate) return '';
    var parts = String(isoDate).split('-');
    var dt = parts.length === 3 ? new Date(Number(parts[0]), Number(parts[1]) - 1, Number(parts[2])) : new Date(isoDate);
    if (isNaN(dt.getTime())) return isoDate;
    return dt.toLocaleDateString(undefined, { weekday: 'short', day: 'numeric' });
  }
  function smooth(pts) {
    if (pts.length < 2) return '';
    var d = 'M' + pts[0][0] + ',' + pts[0][1];
    for (var i = 0; i < pts.length - 1; i++) {
      var p0 = pts[i - 1] || pts[i], p1 = pts[i], p2 = pts[i + 1], p3 = pts[i + 2] || p2;
      var c1x = p1[0] + (p2[0] - p0[0]) / 6, c1y = p1[1] + (p2[1] - p0[1]) / 6, c2x = p2[0] - (p3[0] - p1[0]) / 6, c2y = p2[1] - (p3[1] - p1[1]) / 6;
      d += ' C' + c1x.toFixed(2) + ',' + c1y.toFixed(2) + ' ' + c2x.toFixed(2) + ',' + c2y.toFixed(2) + ' ' + p2[0] + ',' + p2[1];
    }
    return d;
  }

  /* ---------- Render Dynamic Bars ---------- */
  function renderBars(week) {
    var days = week.map(function (c) { return fmtShortDay(c.CheckInDate); });
    var defs = {
      movement: week.length ? {
        vals: week.map(function (c) { return Number(c.MovementMinutes || 0); }), max: 40, unit: ' min', goal: 21, goalLabel: 'Daily goal · 21 min',
        color: function (v, i, hi) { return hi ? 'linear-gradient(180deg,#5fae7f,#8fd0a8)' : 'linear-gradient(180deg,#a8dcbb,#d4f0de)'; }
      } : null,
      focus: week.length ? {
        vals: week.map(function (c) { return Number(c.FocusHours || 0); }), max: 6, unit: 'h',
        color: function (v, i, hi) { return hi ? 'linear-gradient(180deg,#9a7fd1,#b9a3e6)' : 'linear-gradient(180deg,#ddd2f6,#ece6fb)'; }
      } : null,
      spend: week.length ? {
        vals: week.map(function (c) { return Number(c.SpendAmount || 0); }), max: Math.max(65, Math.max.apply(null, week.map(function (c) { return Number(c.SpendAmount || 0); })) * 1.15), prefix: '$', zeroLabel: 'No-spend',
        color: function (v, i, hi) { return hi ? 'linear-gradient(180deg,#e3b450,#f3d58c)' : 'linear-gradient(180deg,#f5d98f,#fcefc9)'; }
      } : null
    };

    $$('[data-pe="bars"]').forEach(function (el) {
      var s = defs[el.getAttribute('data-set')];
      if (!s || !s.vals.length) {
        el.style.display = 'block';
        el.innerHTML = emptyHtml('No activity yet. Your data will appear here once you start using the application.');
        return;
      }
      el.style.display = '';
      var maxI = s.vals.indexOf(Math.max.apply(null, s.vals));
      el.style.gridTemplateColumns = 'repeat(' + s.vals.length + ',1fr)';
      var h = '';
      s.vals.forEach(function (v, i) {
        var hi = i === maxI && v > 0, pct = Math.min(100, Math.max(0, v / s.max * 100)), label = (s.prefix || '') + v + (s.unit || '');
        var zero = v === 0;
        var bg = zero ? (s.zeroLabel ? C.mint : '#e7dcf3') : s.color(v, i, hi);
        h += '<div class="pe-bar-col' + (hi ? ' hi' : '') + '"><div class="pe-bar-val">' + (zero && s.zeroLabel ? '✓' : label) + '</div>' +
          '<div class="pe-bar-track"><div class="pe-bar' + (zero ? ' zero' : '') + '" style="height:' + pct + '%;background:' + bg + ';animation-delay:' + (i * 70) + 'ms" data-tip="' + esc(days[i]) + ' · ' + esc(zero && s.zeroLabel ? s.zeroLabel : label) + '"></div></div>' +
          '<div class="pe-bar-label">' + esc(days[i]) + '</div></div>';
      });
      el.innerHTML = h;
      if (s.goal) {
        var g = document.createElement('div'); g.className = 'pe-goal';
        el.appendChild(g);
        requestAnimationFrame(function place() {
          var tr = el.querySelector('.pe-bar-track'); if (!tr || !tr.offsetHeight) { return setTimeout(function () { requestAnimationFrame(place); }, 200); }
          var top = tr.offsetTop + tr.offsetHeight * (1 - s.goal / s.max); g.style.top = top + 'px'; g.innerHTML = '<span>' + s.goalLabel + '</span>';
        });
      }
    });
  }

  /* ---------- Paired Bars (Insights) ---------- */
  function renderPaired(week) {
    $$('[data-pe="paired"]').forEach(function (el) {
      if (!week.length) {
        el.style.display = 'block';
        el.innerHTML = emptyHtml('No paired sleep and focus logs yet.');
        return;
      }
      el.style.display = '';
      el.style.gridTemplateColumns = 'repeat(' + week.length + ',1fr)';
      var h = '';
      week.forEach(function (c, i) {
        var d = fmtShortDay(c.CheckInDate), sl = Number(c.SleepHours || 0), fo = Number(c.FocusScore || 0);
        h += '<div class="pe-bar-col"><div class="pe-bar-val"><span style="color:#b8456a">' + sl.toFixed(1) + 'h</span> · <span style="color:#6c51a3">' + fo.toFixed(1) + '</span></div><div class="pe-bar-track">' +
          '<div class="pe-bar" style="height:' + Math.min(100, sl * 10) + '%;background:linear-gradient(180deg,#e58aa5,#f7c9d6);animation-delay:' + (i * 70) + 'ms" data-tip="' + esc(d) + ' · ' + sl + 'h sleep"></div>' +
          '<div class="pe-bar" style="height:' + Math.min(100, fo * 10) + '%;background:linear-gradient(180deg,#a68ce0,#d9cdf5);animation-delay:' + (i * 70 + 120) + 'ms" data-tip="' + esc(d) + ' · focus ' + fo + '/10" data-tip2="logged day"></div>' +
          '</div><div class="pe-bar-label">' + esc(d) + '</div></div>';
      });
      el.innerHTML = h;
    });
  }

  /* ---------- Line Chart (Mind Mood/Stress) ---------- */
  function renderLineCharts(week) {
    $$('[data-pe="line"][data-set="moodstress"]').forEach(function (el, k) {
      if (week.length < 2) {
        el.innerHTML = emptyHtml(week.length === 0 ? 'No mood & stress logs yet.' : 'Log at least 2 days to see mood & stress curves.');
        return;
      }
      var labels = week.map(function (c) { return fmtDayNum(c.CheckInDate); });
      var series = [
        { name: 'Mood', color: '#5ea3d1', fill: '#5ea3d1', vals: week.map(function (c) { return Number(c.MoodScore || 0); }) },
        { name: 'Stress', color: '#c2476b', vals: week.map(function (c) { return Number(c.StressScore || 0); }) }
      ];
      var n = labels.length, X = function (i) { return +(i / (n - 1) * 100).toFixed(2); }, Y = function (v) { return +((1 - v / 10) * 100).toFixed(2); };
      var h = '<div class="pe-plot">';
      [0, 2, 4, 6, 8, 10].forEach(function (t) { h += '<div class="pe-grid" style="top:' + Y(t) + '%"><span>' + t + '</span></div>'; });
      labels.forEach(function (l, i) { h += '<div class="pe-xl" style="left:' + X(i) + '%">' + esc(l) + '</div>'; });
      var svg = '<svg viewBox="0 0 100 100" preserveAspectRatio="none"><defs>';
      series.forEach(function (se, j) { if (se.fill) svg += '<linearGradient id="peg' + k + '_' + j + '" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="' + se.fill + '" stop-opacity=".28"/><stop offset="1" stop-color="' + se.fill + '" stop-opacity="0"/></linearGradient>'; });
      svg += '</defs>';
      var dots = '';
      series.forEach(function (se, j) {
        var pts = se.vals.map(function (v, i) { return [X(i), Y(v)]; });
        var d = smooth(pts);
        if (se.fill) svg += '<path d="' + d + ' L' + pts[pts.length - 1][0] + ',100 L' + pts[0][0] + ',100 Z" fill="url(#peg' + k + '_' + j + ')"/>';
        svg += '<path d="' + d + '" fill="none" stroke="' + se.color + '" stroke-width="2.6" stroke-linecap="round" vector-effect="non-scaling-stroke"/>';
        se.vals.forEach(function (v, i) { dots += '<div class="pe-dot" style="left:' + X(i) + '%;top:' + Y(v) + '%;border-color:' + se.color + '" data-tip="' + se.name + ' · ' + v + ' / 10" data-tip2="' + esc(labels[i]) + '"></div>'; });
      });
      svg += '</svg>';
      h += '<div class="pe-svg-wrap">' + svg + '</div>' + dots + '</div>';
      el.innerHTML = h;
    });
  }

  /* ---------- Donuts ---------- */
  function renderDonuts(week) {
    var rested = week.filter(function (c) { return Number(c.SleepHours || 0) >= 7; }).length;
    var shortN = week.length - rested;

    var tagMap = {};
    var tagColors = ['#7cc496', '#7db8e0', '#b09ae2', '#ec9fb5', '#efc56a'];
    week.forEach(function (c) {
      if (c.FeelingTag) tagMap[c.FeelingTag] = (tagMap[c.FeelingTag] || 0) + 1;
    });
    var feelingSegs = Object.keys(tagMap).map(function (k, idx) {
      return { l: k, v: tagMap[k], c: tagColors[idx % tagColors.length] };
    });

    var catMap = {};
    week.forEach(function (c) {
      if (Number(c.SpendAmount || 0) > 0) {
        var cat = c.SpendCategory || 'Essentials';
        catMap[cat] = (catMap[cat] || 0) + Number(c.SpendAmount);
      }
    });
    var totalSpend = Object.keys(catMap).reduce(function (s, k) { return s + catMap[k]; }, 0);
    var spendSegs = Object.keys(catMap).map(function (k, idx) {
      return { l: k, v: Math.round(catMap[k]), c: tagColors[(idx + 1) % tagColors.length] };
    });

    var donuts = {
      sleepgoal: week.length ? { segs: [{ l: 'Rested nights', v: rested, c: '#d9668a' }, { l: 'Short nights', v: shortN, c: '#f3d07e' }], center: rested + '/' + week.length, sub: 'nights rested' } : null,
      feelings: feelingSegs.length ? { segs: feelingSegs, center: String(feelingSegs.reduce(function (s, x) { return s + x.v; }, 0)), sub: 'feeling tags' } : null,
      spendcat: spendSegs.length ? { segs: spendSegs, center: '$' + Math.round(totalSpend), sub: 'this week', prefix: '$' } : null
    };

    $$('[data-pe="donut"]').forEach(function (el) {
      var key = el.getAttribute('data-set');
      var s = donuts[key];
      if (!s) {
        el.innerHTML = emptyHtml('No data logged yet.');
        return;
      }
      var R = 46, CIR = 2 * Math.PI * R, tot = s.segs.reduce(function (a, b) { return a + b.v; }, 0) || 1, acc = 0, gap = s.segs.filter(function (x) { return x.v > 0; }).length > 1 ? 2.2 : 0;
      var svg = '<svg viewBox="0 0 120 120"><circle cx="60" cy="60" r="' + R + '" fill="none" stroke="#f5eee6" stroke-width="13"/>';
      s.segs.forEach(function (sg, i) {
        if (sg.v <= 0) return;
        var len = sg.v / tot * CIR;
        svg += '<circle class="seg" cx="60" cy="60" r="' + R + '" fill="none" stroke="' + sg.c + '" stroke-width="13" stroke-linecap="butt" stroke-dasharray="' + Math.max(0, len - gap).toFixed(2) + ' ' + (CIR - len + gap).toFixed(2) + '" stroke-dashoffset="' + (-acc).toFixed(2) + '" style="animation-delay:' + (i * 120) + 'ms" data-tip="' + esc(sg.l) + '" data-tip2="' + (s.prefix || '') + sg.v + ' · ' + Math.round(sg.v / tot * 100) + '%"/>';
        acc += len;
      });
      svg += '</svg><div class="pe-donut-center"><b>' + esc(s.center) + '</b><small>' + esc(s.sub) + '</small></div>';
      el.innerHTML = svg;
    });

    $$('[data-pe="donut-legend"]').forEach(function (el) {
      var s = donuts[el.getAttribute('data-set')];
      if (!s) { el.innerHTML = ''; return; }
      var tot = s.segs.reduce(function (a, b) { return a + b.v; }, 0) || 1;
      el.style.marginTop = '16px';
      el.innerHTML = s.segs.map(function (sg) {
        return '<div class="pe-dl-row"><i style="background:' + sg.c + '"></i>' + esc(sg.l) + '<b>' + (s.prefix ? s.prefix + sg.v : Math.round(sg.v / tot * 100) + '%') + '</b></div>';
      }).join('');
    });

    var sleepLeg = $('#health-sleep-legend');
    if (sleepLeg) {
      sleepLeg.innerHTML = week.length
        ? '<span class="pe-chip berry"><i></i>' + rested + ' rested nights</span><span class="pe-chip butter"><i></i>' + shortN + ' short nights</span>'
        : '';
    }
  }

  /* ---------- Mood Mini Bars (Dashboard) ---------- */
  function renderMoodMini(week) {
    var noteEl = $('#dash-mood-note');
    $$('[data-pe="mood-mini"]').forEach(function (el) {
      if (!week.length) {
        el.innerHTML = emptyHtml('No activity yet. Log how you feel above to track your mood.');
        if (noteEl) noteEl.textContent = 'No check-ins recorded yet.';
        return;
      }
      el.innerHTML = week.map(function (c, i) {
        var v = Number(c.MoodScore || 0);
        var d = fmtShortDay(c.CheckInDate);
        var col = v >= 8 ? '#8cc1e6' : v >= 6.5 ? '#a8dcbb' : v >= 5.5 ? '#f6d98f' : '#f2b6c6';
        return '<div class="m"><em>' + v.toFixed(1) + '</em><div style="height:' + Math.min(100, v * 10) + '%;background:linear-gradient(180deg,' + col + ',' + col + '99);animation-delay:' + (i * 80) + 'ms" data-tip="' + esc(d) + ' · ' + esc(c.FeelingTag || 'Logged') + '" data-tip2="' + v.toFixed(1) + ' / 10"></div><span>' + esc(d.charAt(0)) + '</span></div>';
      }).join('');
      if (noteEl) {
        var best = week.reduce(function (a, b) { return Number(b.MoodScore || 0) > Number(a.MoodScore || 0) ? b : a; }, week[0]);
        noteEl.textContent = 'Brightest day: ' + fmtDayNum(best.CheckInDate) + ' (' + Number(best.MoodScore).toFixed(1) + '/10).';
      }
    });
  }

  /* ---------- Goals (Finance) ---------- */
  function renderGoals(goals) {
    $$('[data-pe="goals"]').forEach(function (el) {
      if (!Array.isArray(goals) || !goals.length) {
        el.innerHTML = emptyHtml('No savings goals yet. Click "+ Add goal" to create one.');
        return;
      }
      var gradients = {
        peach: 'linear-gradient(90deg,#ec9fb5,#f0a07a)',
        mint: 'linear-gradient(90deg,#7cc496,#b6e3c6)',
        lilac: 'linear-gradient(90deg,#a68ce0,#d2c4f3)'
      };
      el.innerHTML = goals.map(function (g, i) {
        var now = Number(g.SavedAmount || 0), target = Math.max(1, Number(g.TargetAmount || 100)), p = Math.min(100, Math.round(now / target * 100));
        var grad = gradients[g.ColorScheme] || gradients.mint;
        return '<div class="pe-goal-item"><div class="pe-goal-top"><b style="font-weight:600">' + esc(g.Title) + '</b><span>$' + now.toLocaleString() + ' of $' + target.toLocaleString() + ' · ' + p + '%</span></div><div class="pe-goal-track"><div class="pe-goal-fill" style="width:' + p + '%;background:' + grad + ';animation-delay:' + (i * 150) + 'ms" data-tip="' + esc(g.Title) + '" data-tip2="' + p + '% saved"></div></div></div>';
      }).join('');
    });
  }

  /* ---------- Focus Timer ---------- */
  (function () {
    var total = 50 * 60, left = 24 * 60 + 18, run = null, session = 1;
    var txt = $('#pe-timer-txt'), arc = $('#pe-timer-arc'), btn = $('#pe-timer-toggle'), end = $('#pe-timer-end'), note = $('#pe-timer-note');
    if (!txt) return;
    var CIR = 2 * Math.PI * 88;
    function draw() {
      var m = Math.floor(left / 60), s = left % 60; txt.textContent = m + ':' + (s < 10 ? '0' : '') + s; arc.style.strokeDashoffset = (CIR * (1 - left / total)).toFixed(1);
      $$('#pe-sessions i').forEach(function (x, i) { x.classList.toggle('on', i < session); }); txt.nextElementSibling.textContent = 'of 50 min · session ' + session + ' of 4';
    }
    function stop() { clearInterval(run); run = null; btn.textContent = 'Resume'; }
    btn.addEventListener('click', function () {
      if (run) { stop(); note.textContent = 'Paused. Take a breath, then come back.'; return; }
      btn.textContent = 'Pause'; note.textContent = 'No rush. Just this one thing.';
      run = setInterval(function () { left--; if (left <= 0) { stop(); note.textContent = 'Session complete. Lovely work ✦'; session = Math.min(4, session + 1); left = total; btn.textContent = 'Start'; } draw(); }, 1000);
    });
    end.addEventListener('click', function () { if (run) stop(); left = total; btn.textContent = 'Start'; note.textContent = 'Session ended. Well done for showing up.'; session = Math.min(4, session + 1); draw(); });
    draw();
  })();

  /* ---------- Tasks (DB-Driven StudyTasks) ---------- */
  var taskApi = (function () {
    var list = $('#pe-tasks'); if (!list) return {};
    function update() {
      var all = $$('.pe-task', list), d = all.filter(function (t) { return t.classList.contains('done'); }).length;
      var cnt = $('#pe-task-count'), bar = $('#pe-task-bar'), mDone = $('#study-tasks-done');
      if (cnt) cnt.textContent = d + ' of ' + all.length + ' done';
      if (bar) bar.style.width = (all.length ? d / all.length * 100 : 0) + '%';
      if (mDone) mDone.textContent = d + ' completed';
    }
    function hydrateTasks(tasks) {
      if (!Array.isArray(tasks) || !tasks.length) {
        list.innerHTML = emptyHtml('No tasks yet. Click "+ Add task" to create your first step.');
        update();
        return;
      }
      list.innerHTML = tasks.map(function (t) {
        return '<div class="pe-task' + (t.IsDone ? ' done' : '') + '" data-task-id="' + esc(t.Id) + '">' +
          '<div class="pe-check">✓</div>' +
          '<div><div class="pe-task-title">' + esc(t.Title) + '</div><div class="pe-task-sub">' + esc(t.Subject) + '</div></div>' +
          '<span class="pe-chip ' + esc(t.ChipColor || 'mint') + '">' + esc(t.ChipLabel || 'Anytime') + '</span>' +
          '</div>';
      }).join('');
      update();
    }
    list.addEventListener('click', function (e) {
      var t = e.target.closest('.pe-task');
      if (!t) return;
      t.classList.toggle('done');
      update();
      var taskId = t.getAttribute('data-task-id');
      if (taskId) {
        fetch('/Workspace/ToggleTask', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ id: taskId, isDone: t.classList.contains('done') })
        }).catch(function () {});
      }
    });
    var addBtn = $('#pe-add-task');
    if (addBtn) addBtn.addEventListener('click', function () { $('#pe-add-row').classList.toggle('show'); $('#pe-task-input').focus(); });
    async function add() {
      var inp = $('#pe-task-input'); if (!inp) return;
      var v = inp.value.trim(); if (!v) return;
      inp.value = '';
      var empty = list.querySelector('.pe-empty-inline');
      if (empty) empty.remove();
      var d = document.createElement('div'); d.className = 'pe-task';
      d.innerHTML = '<div class="pe-check">✓</div><div><div class="pe-task-title"></div><div class="pe-task-sub">Added just now</div></div><span class="pe-chip mint">Anytime</span>';
      d.querySelector('.pe-task-title').textContent = v;
      list.appendChild(d);
      update();
      try {
        var res = await fetch('/Workspace/AddTask', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ title: v, subject: 'Added just now', chipLabel: 'Anytime', chipColor: 'mint' })
        });
        var data = await res.json();
        if (data && data.task && data.task.Id) {
          d.setAttribute('data-task-id', data.task.Id);
        }
      } catch (e) {}
    }
    var saveBtn = $('#pe-task-save');
    if (saveBtn) saveBtn.addEventListener('click', add);
    var taskInp = $('#pe-task-input');
    if (taskInp) taskInp.addEventListener('keydown', function (e) { if (e.key === 'Enter') add(); });
    update();
    return { hydrateTasks: hydrateTasks };
  })();

  /* ---------- Habit Grid (DB-Driven HabitEntries) ---------- */
  var habitApi = (function () {
    var tb = $('#pe-habit'); if (!tb) return {};
    function count() {
      var on = $$('td.c.on', tb).length, all = $$('td.c', tb).length;
      var el = $('#pe-routine-count');
      if (el) el.textContent = on + ' / ' + all;
      var resets = $('#everyday-home-resets');
      if (resets) resets.textContent = $$('tr.r0 td.c.on', tb).length + ' / 7';
    }
    function hydrateHabits(entries) {
      var header = tb.querySelector('tr');
      tb.innerHTML = '';
      if (header) tb.appendChild(header);
      if (!Array.isArray(entries) || !entries.length) {
        tb.insertAdjacentHTML('beforeend', '<tr><td colspan="8" style="padding:18px;text-align:center;color:var(--p-ink-muted)">No habits tracked yet. Click "+ Add habit" to start your weekly anchors.</td></tr>');
        count();
        return;
      }
      var map = {};
      entries.forEach(function (e) {
        if (!map[e.RowIndex]) map[e.RowIndex] = [e.HabitName, [0, 0, 0, 0, 0, 0, 0]];
        map[e.RowIndex][1][e.DayIndex] = e.IsCompleted ? 1 : 0;
      });
      var built = Object.keys(map).sort(function (a, b) { return Number(a) - Number(b); }).map(function (k) { return map[k]; });
      var html = '';
      built.forEach(function (r, rIdx) {
        html += '<tr class="r' + rIdx + '"><td class="n">' + esc(r[0]) + '</td>' + r[1].map(function (v, dIdx) {
          return '<td class="c' + (v ? ' on' : '') + '" data-row="' + rIdx + '" data-day="' + dIdx + '">' + (v ? '✓' : '·') + '</td>';
        }).join('') + '</tr>';
      });
      tb.insertAdjacentHTML('beforeend', html);
      count();
    }
    tb.addEventListener('click', function (e) {
      var c = e.target.closest('td.c'); if (!c) return;
      c.classList.toggle('on');
      var isOn = c.classList.contains('on');
      c.textContent = isOn ? '✓' : '·';
      count();
      fetch('/Workspace/ToggleHabit', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          rowIndex: parseInt(c.getAttribute('data-row'), 10),
          dayIndex: parseInt(c.getAttribute('data-day'), 10),
          isCompleted: isOn
        })
      }).catch(function () {});
    });
    var addHabitBtn = $('#pe-add-habit');
    if (addHabitBtn) addHabitBtn.addEventListener('click', function () { $('#pe-add-habit-row').classList.toggle('show'); $('#pe-habit-input').focus(); });
    var saveHabitBtn = $('#pe-habit-save');
    if (saveHabitBtn) saveHabitBtn.addEventListener('click', async function () {
      var inp = $('#pe-habit-input'); if (!inp || !inp.value.trim()) return;
      var name = inp.value.trim(); inp.value = '';
      await fetch('/Workspace/AddHabit', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ habitName: name })
      });
      if (window.PulseApp && window.PulseApp.sync) window.PulseApp.sync();
    });
    return { hydrateHabits: hydrateHabits };
  })();

  /* ---------- Interactive Goal & Experiment Buttons ---------- */
  var addGoalBtn = $('#pe-add-goal');
  if (addGoalBtn) {
    addGoalBtn.addEventListener('click', async function () {
      var title = window.prompt('Goal title (e.g. Emergency fund, Book budget):');
      if (!title || !title.trim()) return;
      var target = parseFloat(window.prompt('Target amount ($):', '500') || '500');
      var saved = parseFloat(window.prompt('Amount saved so far ($):', '50') || '0');
      await fetch('/Workspace/AddGoal', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ title: title.trim(), savedAmount: isNaN(saved) ? 0 : saved, targetAmount: isNaN(target) || target <= 0 ? 500 : target, colorScheme: 'mint' })
      });
      if (window.PulseApp && window.PulseApp.sync) window.PulseApp.sync();
    });
  }

  /* ---------- Hydrate All Views from Server State ---------- */
  function hydrateAll(state) {
    var checkIns = Array.isArray(state && state.checkIns) ? state.checkIns : [];
    var week = checkIns.slice(-7);
    var reports = Array.isArray(state && state.reports) ? state.reports : [];
    var m = (state && state.metrics) || {};

    renderBars(week);
    renderPaired(week);
    renderLineCharts(week);
    renderDonuts(week);
    renderMoodMini(week);
    renderGoals(state && state.goals);
    taskApi.hydrateTasks(state && state.tasks);
    habitApi.hydrateHabits(state && state.habits);

    var setT = function (sel, val) { var el = $(sel); if (el) el.textContent = val; };

    // Health metrics
    var avgSl = Number(m.avgSleepHours || 0), slH = Math.floor(avgSl), slM = Math.round((avgSl - slH) * 60);
    setT('#health-avg-sleep', week.length ? (slH + 'h ' + (slM < 10 ? '0' : '') + slM + 'm') : '0h 00m');
    setT('#health-sleep-sub', week.length ? ('Based on ' + week.length + ' night(s)') : 'No sleep logs yet');
    setT('#health-avg-energy', m.averageEnergy || '0.0 / 10');
    setT('#health-energy-sub', m.energyTrend || 'No check-ins yet');
    setT('#health-movement', (m.totalMovementMinutes || 0) + ' min');
    setT('#health-checkins', String(m.healthReportCount || 0));
    setT('#health-sleep-note', week.length ? ('Your 7-hour sleep goal was met on ' + week.filter(function (c) { return Number(c.SleepHours || 0) >= 7; }).length + ' of ' + week.length + ' nights.') : 'Log a check-in or report to see your sleep trend.');
    setT('#health-movement-note', week.length ? ((m.totalMovementMinutes || 0) + ' of 150 minutes this week.') : 'No movement logged yet this week.');

    var latest = checkIns.length ? checkIns[checkIns.length - 1] : null;
    if (latest) {
      var lh = Math.floor(latest.SleepHours || 0), lm = Math.round(((latest.SleepHours || 0) - lh) * 60);
      setT('#health-today-sleep', lh + 'h ' + (lm < 10 ? '0' : '') + lm + 'm');
      setT('#health-today-energy', Number(latest.EnergyScore || 0).toFixed(1) + ' / 10');
      setT('#health-today-move', (latest.MovementMinutes || 0) + ' / 30 min');
      $('#health-today-sleep-bar').style.width = Math.min(100, (latest.SleepHours || 0) * 10) + '%';
      $('#health-today-energy-bar').style.width = Math.min(100, (latest.EnergyScore || 0) * 10) + '%';
      $('#health-today-move-bar').style.width = Math.min(100, Math.round((latest.MovementMinutes || 0) / 30 * 100)) + '%';
      setT('#health-today-badge', '✦ Latest log: ' + fmtDayNum(latest.CheckInDate));
      setT('#health-insight-title', 'Better rest. A clearer head.');
      setT('#health-insight-body', 'Your average energy is ' + (m.averageEnergy || '0/10') + ' across ' + checkIns.length + ' check-ins.');
      setT('#health-insight-meta', checkIns.length + ' check-ins recorded');
    } else {
      setT('#health-today-sleep', '0h 00m');
      setT('#health-today-energy', '0 / 10');
      setT('#health-today-move', '0 / 30 min');
      if ($('#health-today-sleep-bar')) $('#health-today-sleep-bar').style.width = '0%';
      if ($('#health-today-energy-bar')) $('#health-today-energy-bar').style.width = '0%';
      if ($('#health-today-move-bar')) $('#health-today-move-bar').style.width = '0%';
      setT('#health-today-badge', 'No entry logged for today yet');
      setT('#health-insight-title', 'Waiting for your rhythm.');
      setT('#health-insight-body', 'As you record sleep and energy check-ins, Pulse highlights how rest affects your next day.');
      setT('#health-insight-meta', '0 check-ins recorded');
    }

    var healthReports = reports.filter(function (r) { return r.domain === 'health'; }).slice(0, 3);
    var hrList = $('#health-recent-moments');
    if (hrList) {
      hrList.innerHTML = healthReports.length
        ? healthReports.map(function (r) { return '<div class="pa-moment-item accent-health"><div class="pa-moment-info"><div class="pa-moment-title">' + esc(r.title) + '</div><div class="pa-moment-meta">' + esc(r.time || r.date) + '</div></div><span class="pe-chip berry">' + esc(r.tag || 'Health') + '</span></div>'; }).join('')
        : emptyHtml('No health reports yet.');
    }

    // Mind metrics & shades
    setT('#mind-avg-mood', week.length ? (Number(m.avgMood || 0).toFixed(1) + ' / 10') : '0.0 / 10');
    setT('#mind-mood-sub', week.length ? ('Across ' + week.length + ' day(s)') : 'No mood entries yet');
    setT('#mind-avg-stress', week.length ? (Number(m.avgStress || 0).toFixed(1) + ' / 10') : '0.0 / 10');
    setT('#mind-stress-sub', week.length ? 'Self-reported average' : 'No stress logs yet');
    setT('#mind-mindful', (m.mindfulMinutes || 0) + ' min');
    setT('#mind-checkins', Math.min(7, week.length) + ' / 7');
    setT('#mind-line-note', week.length >= 2 ? 'Mood and stress curves plotted from your database check-ins.' : 'Log check-ins to reveal your mood and stress curves.');

    var shades = $('#mind-shades-grid');
    if (shades) {
      if (!week.length) {
        shades.innerHTML = '<div style="grid-column:1/-1">' + emptyHtml('No daily mood shades yet. Your activity will appear here.') + '</div>';
      } else {
        shades.innerHTML = week.map(function (c) {
          var score = Number(c.MoodScore || 0);
          var bg = score >= 8 ? '#e3f2fb' : score >= 7 ? '#e4f7ed' : score >= 5.5 ? '#fef3d6' : '#fcecee';
          var moodLbl = score >= 8.5 ? 'Great' : score >= 7 ? 'Good' : score >= 5.5 ? 'Okay' : 'Low';
          return '<div class="pa-shade-col" style="background-color:' + bg + ';"><div class="pa-shade-day">' + esc(fmtDayNum(c.CheckInDate)) + '</div><div class="pa-shade-score">' + score.toFixed(1) + '</div><div class="pa-shade-mood">' + moodLbl + '</div>' + (c.FeelingTag ? '<div class="pa-shade-tag">' + esc(c.FeelingTag) + '</div>' : '') + '</div>';
        }).join('');
      }
    }

    var reflList = $('#mind-reflections-list');
    if (reflList) {
      var notes = checkIns.filter(function (c) { return c.ReflectionNote; }).slice(-3).reverse();
      reflList.innerHTML = notes.length
        ? notes.map(function (c) { return '<div class="pa-moment-item"><div class="pa-moment-info"><div class="pa-moment-title">“' + esc(c.ReflectionNote) + '”</div><div class="pa-moment-meta">' + esc(fmtDayNum(c.CheckInDate)) + '</div></div><span class="pa-moment-pill" style="background-color:#e3f2fb;color:#1d5b88">' + esc(c.FeelingTag || 'Logged') + '</span></div>'; }).join('')
        : emptyHtml('No reflections recorded yet.');
    }

    // Finance metrics
    setT('#finance-nospend', (m.noSpendDays || 0) + ' of 7');
    setT('#finance-nospend-sub', week.length ? (m.noSpendDays + ' no-spend day(s)') : 'No spending logs yet');
    setT('#finance-mindful', Math.round(m.mindfulPurchasePct || 0) + '%');
    setT('#finance-peace', week.length ? (Number(m.avgPeaceScore || 0).toFixed(1) + ' / 10') : '0.0 / 10');
    setT('#finance-peace-sub', week.length ? 'Average logged calm score' : 'Appears after check-ins');
    setT('#finance-spend-note', week.length ? ((m.noSpendDays || 0) + ' no-spend day(s) this week.') : 'No spending records logged yet.');
    setT('#finance-callout-meta', week.length + ' days tracked');

    // Study metrics
    setT('#study-hours', Number(m.totalFocusHours || 0).toFixed(1) + ' hrs');
    setT('#study-hours-sub', week.length ? ('Across ' + week.length + ' day(s)') : 'No study logs yet');
    setT('#study-sessions', String(week.filter(function (c) { return Number(c.FocusHours || 0) > 0; }).length));
    setT('#study-flow', week.length ? (Number(m.avgFocusScore || 0).toFixed(1) + ' / 10') : '0.0 / 10');
    setT('#study-focus-note', week.length ? 'Daily focus hours plotted from your check-in records.' : 'No focus sessions logged yet.');
    setT('#study-callout-meta', week.length + ' check-ins recorded');

    // Insights metrics
    if (checkIns.length >= 2 || reports.length >= 2) {
      setT('#ins-1-title', 'Rested nights. Clearer mornings.');
      setT('#ins-1-body', 'Across ' + checkIns.length + ' check-ins and ' + reports.length + ' reports, nights with 7h+ rest pair with higher focus (' + (m.avgFocusScore || 0) + '/10 avg).');
      setT('#ins-2-title', 'Consistency builds calmer days.');
      setT('#ins-2-body', 'Movement averaged ' + (week.length ? Math.round((m.totalMovementMinutes || 0) / week.length) : 0) + ' min/day with average stress ' + (m.avgStress || 0) + '/10.');
      setT('#insights-paired-note', 'When sleep rose above 7 hours, focus followed.');
    } else {
      setT('#ins-1-title', 'No patterns yet.');
      setT('#ins-1-body', 'Your connections will appear here once you start logging daily check-ins and reports.');
      setT('#ins-2-title', 'Your rhythm takes shape with time.');
      setT('#ins-2-body', 'Log mood, movement, and sleep entries to discover personal correlations.');
      setT('#insights-paired-note', 'No paired sleep and focus data yet.');
    }

    // Dashboard Pulse noticed + Next small step
    if (checkIns.length >= 2 || reports.length >= 2) {
      setT('#dash-insight-heading', 'Rested nights. Clearer mornings.');
      setT('#dash-insight-body', 'Average energy is ' + (m.averageEnergy || '0/10') + ' across your recent ' + Math.max(checkIns.length, reports.length) + ' entries.');
      setT('#dash-insight-meta', 'Based on ' + checkIns.length + ' check-ins & ' + reports.length + ' reports');
      var itags = $('#dash-insight-tags');
      if (itags) itags.innerHTML = '<span class="pa-insight-chip">Health ↔ Study</span>';
    } else {
      setT('#dash-insight-heading', 'No patterns noticed yet.');
      setT('#dash-insight-body', 'Your data will appear here once you start logging daily check-ins or reports.');
      setT('#dash-insight-meta', reports.length + ' reports · ' + checkIns.length + ' check-ins');
      var itagsEmpty = $('#dash-insight-tags');
      if (itagsEmpty) itagsEmpty.innerHTML = '';
    }

    // Experiments & Dashboard Experiment Card
    var exps = Array.isArray(state && state.experiments) ? state.experiments : [];
    var dashRow = $('#dash-streak-row'), dashCap = $('#streak-caption');
    if (exps.length) {
      var firstExp = exps[0];
      setT('#dash-exp-heading', firstExp.Title);
      setT('#dash-exp-body', firstExp.Description);
      if (dashRow) {
        var boxes = '';
        for (var d = 1; d <= firstExp.TotalDays; d++) {
          var isDone = d <= firstExp.CompletedDays;
          var isActive = d === firstExp.CurrentDay && !isDone;
          boxes += '<div class="pa-streak-box' + (isDone ? ' done' : '') + (isActive ? ' active" id="streak-day-5' : '') + '">' + (isDone ? '✓' : d) + '</div>';
        }
        dashRow.innerHTML = boxes;
      }
      if (dashCap) dashCap.textContent = 'Day ' + firstExp.CurrentDay + ' of ' + firstExp.TotalDays + ' · Tap to check in →';
    } else {
      setT('#dash-exp-heading', 'No active experiment yet.');
      setT('#dash-exp-body', 'Your data will appear here once you start using the application.');
      if (dashRow) dashRow.innerHTML = '';
      if (dashCap) dashCap.textContent = 'Go to Experiments to begin →';
    }

    var expList = $('#experiments-list');
    if (expList) {
      if (!exps.length) {
        expList.innerHTML = '<div class="pa-card" style="grid-column:1/-1;text-align:center;padding:34px"><h3 class="pa-card-title">No experiments yet</h3><p class="pa-card-sub" style="margin-top:6px">Your data will appear here once you start an experiment.</p><button class="pe-btn primary" id="start-first-experiment-btn" style="margin-top:14px" type="button">+ Start 7-day screen-free wind-down</button></div>';
        var startExp = $('#start-first-experiment-btn');
        if (startExp) {
          startExp.addEventListener('click', async function () {
            await fetch('/Workspace/AddExperiment', {
              method: 'POST',
              headers: { 'Content-Type': 'application/json' },
              body: JSON.stringify({ title: 'A screen-free wind-down', description: 'Put your phone away 30 minutes before bed.', totalDays: 7, themeColor: 'green' })
            });
            if (window.PulseApp && window.PulseApp.sync) window.PulseApp.sync();
          });
        }
      } else {
        expList.innerHTML = exps.map(function (ex) {
          var isGreen = ex.ThemeColor !== 'lilac';
          var boxes = '';
          for (var d = 1; d <= ex.TotalDays; d++) {
            var isDone = d <= ex.CompletedDays, isAct = d === ex.CurrentDay && !isDone;
            boxes += '<div class="pa-streak-box' + (isDone ? ' done' : '') + (isAct ? ' active' : '') + '">' + (isDone ? '✓' : d) + '</div>';
          }
          return '<div class="' + (isGreen ? 'pa-card-green' : 'pa-card-insight') + '"><div class="' + (isGreen ? 'pa-green-kicker' : 'pa-insight-kicker') + '">Active experiment · Day ' + ex.CurrentDay + ' of ' + ex.TotalDays + '</div><h3 class="' + (isGreen ? 'pa-green-heading' : 'pa-insight-heading') + '">' + esc(ex.Title) + '</h3><p class="' + (isGreen ? 'pa-green-body' : 'pa-insight-body') + '">' + esc(ex.Description) + '</p><div class="pa-streak-row">' + boxes + '</div><button class="pe-btn ghost pe-step-exp" data-exp-id="' + esc(ex.Id) + '" style="margin-top:12px" type="button">Check in today ✓</button></div>';
        }).join('');
        $$('.pe-step-exp', expList).forEach(function (b) {
          b.addEventListener('click', async function () {
            await fetch('/Workspace/StepExperiment', {
              method: 'POST',
              headers: { 'Content-Type': 'application/json' },
              body: JSON.stringify({ id: b.getAttribute('data-exp-id'), done: true })
            });
            if (window.PulseApp && window.PulseApp.sync) window.PulseApp.sync();
          });
        });
      }
    }

    // Everyday metrics & timeline
    setT('#everyday-offline', String(m.noSpendDays || 0));
    setT('#everyday-checkins', String(reports.length + checkIns.length));
    var tl = $('#everyday-timeline'), rt = $('#everyday-routines');
    var habitsList = Array.isArray(state && state.habits) ? state.habits : [];
    if (tl) {
      if (!habitsList.length && !reports.length) {
        tl.innerHTML = emptyHtml('No everyday rituals tracked yet. Add a habit or report to build your pace.');
      } else {
        var uniqueHabits = [];
        habitsList.forEach(function (h) { if (uniqueHabits.indexOf(h.HabitName) === -1) uniqueHabits.push(h.HabitName); });
        tl.innerHTML = uniqueHabits.slice(0, 3).map(function (name, i) {
          var cls = i % 2 === 0 ? 'mint' : 'lilac';
          return '<div class="pe-tl-item ' + cls + '"><small>Daily anchor</small><b>' + esc(name) + '</b><span>Tracked in your weekly grid</span></div>';
        }).join('') || emptyHtml('No rituals logged yet.');
      }
    }
    if (rt) {
      var names = [];
      habitsList.forEach(function (h) { if (names.indexOf(h.HabitName) === -1) names.push(h.HabitName); });
      rt.innerHTML = names.length
        ? names.slice(0, 3).map(function (n) { return '<div class="pa-moment-item"><div class="pa-moment-info"><div class="pa-moment-title">' + esc(n) + '</div><div class="pa-moment-meta">Active weekly anchor</div></div><span class="pa-moment-pill">Ritual</span></div>'; }).join('')
        : emptyHtml('No routines yet.');
    }
  }

  window.PulseEnhance = {
    hydrateAll: hydrateAll,
    hydrateTasks: taskApi.hydrateTasks,
    hydrateHabits: habitApi.hydrateHabits
  };
})();
