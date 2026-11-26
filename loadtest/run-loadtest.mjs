import autocannon from 'autocannon';
import fs from 'node:fs';
import path from 'node:path';

const API_BASE = 'http://localhost:5000';
const FE_BASE = 'http://localhost:5010';

function runBench(opts) {
  return new Promise((resolve, reject) => {
    const inst = autocannon(opts, (err, res) => {
      if (err) return reject(err);
      resolve(res);
    });
    inst.on('error', reject);
  });
}

function summarize(name, target, connections, res) {
  const totalReqs = res.requests.total || 0;
  const non2xx = res.non2xx || 0;
  const errs = (res.errors || 0) + (res.timeouts || 0) + non2xx;
  const errorRate = totalReqs + (res.errors || 0) + (res.timeouts || 0) > 0
    ? Number(((errs / (totalReqs + (res.errors || 0) + (res.timeouts || 0))) * 100).toFixed(2))
    : 0;
  return {
    stage: name,
    target,
    connections,
    durationSec: res.duration,
    requestsTotal: totalReqs,
    rpsAvg: Number((res.requests.average || 0).toFixed(1)),
    latencyAvgMs: Number((res.latency.average || 0).toFixed(2)),
    latencyP50Ms: Number((res.latency.p50 || 0).toFixed(2)),
    latencyP90Ms: Number((res.latency.p90 || 0).toFixed(2)),
    latencyP99Ms: Number((res.latency.p99 || 0).toFixed(2)),
    errors: res.errors || 0,
    timeouts: res.timeouts || 0,
    non2xx,
    errorRatePct: errorRate
  };
}

const apiRequests = [
  { method: 'GET', path: '/api/games?page=1&pageSize=20' },
  { method: 'GET', path: '/api/categories' },
  { method: 'GET', path: '/api/leaderboard' }
];

const results = [];

console.log('=== 1. Baseline (1 VU) ===');
results.push(summarize('Baseline (1 VU)', 'Backend API (mixed)', 1, await runBench({
  url: API_BASE,
  connections: 1,
  duration: 6,
  requests: apiRequests
})));
results.push(summarize('Baseline (1 VU)', 'Frontend SPA (/)', 1, await runBench({
  url: FE_BASE,
  connections: 1,
  duration: 5
})));

console.log('=== 2. Load Test (Target: 25 & 50 VU) ===');
for (const c of [10, 25, 50]) {
  results.push(summarize(`Load (${c} VU)`, 'Backend API (mixed)', c, await runBench({
    url: API_BASE,
    connections: c,
    duration: 8,
    requests: apiRequests
  })));
}
results.push(summarize('Load (50 VU)', 'Frontend SPA (/)', 50, await runBench({
  url: FE_BASE,
  connections: 50,
  duration: 6
})));

console.log('=== 3. Stress Test (100 -> 200 -> 350 -> 500 VU) ===');
for (const c of [100, 200, 350, 500]) {
  results.push(summarize(`Stress (${c} VU)`, 'Backend API (mixed)', c, await runBench({
    url: API_BASE,
    connections: c,
    duration: 8,
    timeout: 10,
    requests: apiRequests
  })));
}

console.log('=== 4. Recovery Check (10 VU after stress) ===');
await new Promise((r) => setTimeout(r, 2000));
results.push(summarize('Recovery (10 VU)', 'Backend API (mixed)', 10, await runBench({
  url: API_BASE,
  connections: 10,
  duration: 6,
  requests: apiRequests
})));

console.table(results.map((r) => ({
  Stage: r.stage,
  Target: r.target,
  VU: r.connections,
  RPS: r.rpsAvg,
  'Avg(ms)': r.latencyAvgMs,
  'p50(ms)': r.latencyP50Ms,
  'p99(ms)': r.latencyP99Ms,
  'Err%': r.errorRatePct
})));

const outPath = path.resolve('loadtest-results.json');
fs.writeFileSync(outPath, JSON.stringify({ generatedAt: new Date().toISOString(), results }, null, 2), 'utf8');
console.log(`Saved results to ${outPath}`);
