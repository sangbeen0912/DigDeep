/* Lesson-14 JSON export reader, extended for DigDeep. No network requests. */
(function (root) {
  'use strict';
  const day = ms => new Date(ms + 9 * 3600000).toISOString().slice(0, 10);
  const unique = (rows, key) => new Set(rows.map(key)).size;
  const rate = (n, d) => d ? n / d : null;
  function read(data) {
    if (!data || typeof data !== 'object' || Array.isArray(data)) throw new Error('Firebase events 노드를 내보낸 JSON을 선택해 주세요.');
    data = data.events || data;
    const rows = [], seen = new Set(); let invalid = 0, duplicates = 0;
    for (const [uid, list] of Object.entries(data)) {
      if (!list || typeof list !== 'object') continue;
      for (const [id, event] of Object.entries(list)) {
        if (!event || typeof event !== 'object' || !/^[a-z0-9_]{1,48}$/.test(event.name || '') ||
            !Number.isFinite(event.time) || event.time < 0 || event.time > 8640000000000000 - 32400000 || !event.session) { invalid++; continue; }
        const identity = uid + '/' + (event.event_id || id);
        if (seen.has(identity)) { duplicates++; continue; }
        seen.add(identity);
        rows.push({...event, uid, id, environment: event.environment || 'legacy'});
      }
    }
    if (!rows.length) throw new Error('읽을 수 있는 이벤트가 없습니다. events 노드 또는 데이터베이스 전체를 내보내 주세요.');
    rows.sort((a, b) => a.time - b.time);
    return {rows, invalid, duplicates};
  }
  function filter(rows, options = {}) {
    return rows.filter(r => (!options.environment || options.environment === 'all' || r.environment === options.environment) &&
      (!options.from || day(r.time) >= options.from) && (!options.to || day(r.time) <= options.to));
  }
  function timeline(rows) {
    const sessions = new Map();
    for (const r of rows) { const k = r.session; if (!sessions.has(k)) sessions.set(k, []); sessions.get(k).push(r); }
    const firstTime = group => group.reduce((min,r)=>Math.min(min,r.time),Infinity);
    return [...sessions.values()].sort((a, b) => firstTime(a) - firstTime(b))
      .flatMap(group => group.sort((a, b) => Number.isInteger(a.seq) && Number.isInteger(b.seq) ? a.seq - b.seq : a.time - b.time));
  }
  function funnel(rows, steps) {
    const counts = steps.map(() => 0), users = new Map();
    for (const r of rows) { if (!users.has(r.uid)) users.set(r.uid, []); users.get(r.uid).push(r); }
    for (const events of users.values()) {
      let cursor = 0;
      for (const r of timeline(events)) {
        if (cursor < steps.length && steps[cursor].test(r)) { counts[cursor]++; cursor++; }
      }
    }
    return steps.map((s, i) => ({name: s.name, users: counts[i], conversion: rate(counts[i], i ? counts[i - 1] : counts[0])}));
  }
  function summarize(rows) {
    const events = name => rows.filter(r => r.name === name);
    const users = unique(rows, r => r.uid), days = new Map(), visits = new Map();
    for (const r of rows) {
      const d = day(r.time); if (!days.has(d)) days.set(d, []); days.get(d).push(r);
      if (!visits.has(r.uid)) visits.set(r.uid, new Set()); visits.get(r.uid).add(d);
    }
    const ends = events('game_over'), starts = events('game_start');
    const offers = new Set(events('reward_offer').filter(r => r.run).map(r => r.uid + '/' + r.run));
    const claims = events('reward_claim');
    const chosen = new Set(events('reward_select').filter(r => offers.has(r.uid + '/' + r.run)).map(r => r.uid + '/' + r.run));
    const claimed = new Set(claims.filter(r => offers.has(r.uid + '/' + r.run)).map(r => r.uid + '/' + r.run));
    const shown = events('ad_show').filter(r => r.kind === 'rewarded');
    const adRewards = events('ad_reward');
    const successes = events('purchase').filter(r => r.state === 'Success');
    // A restored receipt or duplicated callback must not inflate trial revenue.
    const transactions = new Map();
    for (const r of successes) transactions.set(r.uid + '/' + (r.transaction || r.event_id || r.id), r);
    const purchases = [...transactions.values()];
    const trialAmount = purchases.reduce((sum, r) => sum + (r.is_test_purchase === true && r.currency === 'KRW' && Number.isFinite(r.amount) && r.amount >= 0 ? r.amount : 0), 0);
    const spend = new Map();
    for (const r of events('coin_spend')) {
      if (!Number.isFinite(r.amount) || r.amount < 0) continue;
      const key = String(r.where || 'unknown'); if (!spend.has(key)) spend.set(key, {where: key, amount: 0, count: 0});
      const entry = spend.get(key); entry.amount += r.amount; entry.count++;
    }
    const purchaseStates = new Map();
    for (const r of events('purchase')) {
      const key = String(r.product || 'unknown') + ' / ' + String(r.state || 'unknown');
      purchaseStates.set(key, (purchaseStates.get(key) || 0) + 1);
    }
    const stageIds = new Set([...events('hunt_enter'), ...events('hunt_result'), ...events('boss_kill')].map(r => r.stage).filter(Boolean));
    const stages = [...stageIds].map(stage => {
      const enters = events('hunt_enter').filter(r => r.stage === stage), fights = events('hunt_result').filter(r => r.stage === stage);
      return {stage, users: unique(enters, r => r.uid), attempts: fights.length, wins: fights.filter(r => r.success === true).length,
        bosses: unique(events('boss_kill').filter(r => r.stage === stage), r => r.uid)};
    });
    const enhancements = new Map();
    for (const r of events('forge_enhance')) {
      const key = String(r.before); if (!enhancements.has(key)) enhancements.set(key, {before: r.before, count: 0, success: 0, maintain: 0, damage: 0, destroy: 0});
      const e = enhancements.get(key); e.count++; if (['success','maintain','damage','destroy'].includes(r.outcome)) e[r.outcome]++;
    }
    const tutorials = new Map();
    for (const r of events('tutorial_step')) { const key = r.area + ':' + r.step; if (!tutorials.has(key)) tutorials.set(key, new Set()); tutorials.get(key).add(r.uid); }
    const returning = [...visits.values()].filter(s => s.size >= 2).length;
    const validDepths = ends.filter(r => Number.isFinite(r.score) && r.score >= 0).map(r => r.score);
    return {users, eventCount: rows.length, sessions: unique(events('session_start'), r => r.uid + '/' + r.session), plays: starts.length,
      ended: ends.length, regroups: ends.filter(r => r.reason === 'regroup').length,
      meanDepth: validDepths.length ? validDepths.reduce((a,b) => a+b,0)/validDepths.length : null,
      returning, returnRate: rate(returning, users), buyerCount: unique(purchases, r => r.uid), conversion: rate(unique(purchases,r=>r.uid), users),
      trialAmount, interstitials: events('ad_show').filter(r=>r.kind==='interstitial').length,
      rewardedShows: shown.length, rewardedCompletions: adRewards.length, adCompletion: rate(adRewards.length, shown.length),
      offeredRuns: offers.size, selectedRuns: chosen.size, claimedRuns: claimed.size, rewardChoice: rate(chosen.size, offers.size),
      passClaims: claims.filter(r=>r.source==='pass').length, totems: events('totem_claim').length,
      daily: [...days].sort(([a],[b])=>a.localeCompare(b)).map(([date, list])=>({date, users:unique(list,r=>r.uid), plays:list.filter(r=>r.name==='game_start').length})),
      spend:[...spend.values()], purchaseStates:[...purchaseStates].map(([state,count])=>({state,count})), stages,
      enhancements:[...enhancements.values()].sort((a,b)=>a.before-b.before), tutorials:[...tutorials].map(([step,set])=>({step, users:set.size})),
      progression:funnel(rows,[{name:'접속',test:r=>r.name==='session_start'},{name:'첫 채굴',test:r=>r.name==='game_start'},
        {name:'첫 강화',test:r=>r.name==='forge_enhance'},{name:'첫 보스 처치',test:r=>r.name==='boss_kill'}]),
      commerce:funnel(rows,[{name:'접속',test:r=>r.name==='session_start'},{name:'채굴 시작',test:r=>r.name==='game_start'},
        {name:'판 종료',test:r=>r.name==='game_over'},{name:'광고 실제 노출',test:r=>r.name==='ad_show'},
        {name:'시험 구매 성공',test:r=>r.name==='purchase'&&r.state==='Success'}])};
  }
  const api = {day, read, filter, funnel, summarize};
  if (typeof module === 'object' && module.exports) module.exports = api; else root.DigDeepMetrics = api;
})(typeof window === 'undefined' ? globalThis : window);
