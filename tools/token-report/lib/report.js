'use strict';
// Core of the token report: reads a session's transcripts (main + subagents) and builds the
// JSON body for POST /api/agent-token-sessions. No network, no env vars, no stdin.
const fs = require('node:fs');
const path = require('node:path');

const TAIPEI_OFFSET_MS = 8 * 60 * 60 * 1000; // Taiwan has no daylight saving time

/** The main transcript plus every <session_id>/subagents/agent-*.jsonl next to it. */
function transcriptFiles(transcriptPath, sessionId) {
  const files = [transcriptPath];
  const subagentDir = path.join(path.dirname(transcriptPath), sessionId, 'subagents');
  let names = [];
  try {
    names = fs.readdirSync(subagentDir);
  } catch {
    return files; // no subagents in this session
  }
  for (const name of names.sort()) {
    if (/^agent-.*\.jsonl$/.test(name)) files.push(path.join(subagentDir, name));
  }
  return files;
}

/** YYYY-MM-DD in Taipei (UTC+8) for a UTC ISO timestamp, or null when it can't be read. */
function taipeiDate(timestamp) {
  const ms = Date.parse(timestamp);
  if (Number.isNaN(ms)) return null;
  return new Date(ms + TAIPEI_OFFSET_MS).toISOString().slice(0, 10);
}

const nonNegative = (n) => (Number.isFinite(n) && n > 0 ? n : 0);

/** The token counts of one usage object. */
function tokenCounts(usage) {
  return {
    inputTokens: nonNegative(usage.input_tokens),
    outputTokens: nonNegative(usage.output_tokens),
    cacheWriteTokens: nonNegative(usage.cache_creation_input_tokens),
    cacheWrite1hTokens: nonNegative(usage.cache_creation && usage.cache_creation.ephemeral_1h_input_tokens),
    cacheReadTokens: nonNegative(usage.cache_read_input_tokens),
  };
}

/**
 * One usage record per API response. A response is written as several consecutive lines
 * (one per content block) sharing message.id. Their usage objects have been identical so far,
 * but should a later line carry a larger (still growing) output_tokens, the usage with the
 * largest output_tokens wins. The date always comes from the first line, which keeps a
 * response that straddles Taipei midnight on one day.
 */
function usageRecords(jsonlTexts) {
  const byId = new Map(); // message.id -> record, or null when its first line had no readable date
  for (const text of jsonlTexts) {
    for (const line of text.split(/\r?\n/)) {
      if (!line.trim()) continue;
      let entry;
      try {
        entry = JSON.parse(line);
      } catch {
        continue; // a partly written or unknown line
      }
      if (!entry || entry.type !== 'assistant' || entry.isApiErrorMessage === true) continue;
      const message = entry.message;
      const usage = message && message.usage;
      if (!usage || !message.id || !message.model || message.model === '<synthetic>') continue;
      const counts = tokenCounts(usage);
      if (byId.has(message.id)) {
        const record = byId.get(message.id);
        if (record && counts.outputTokens > record.outputTokens) Object.assign(record, counts);
        continue;
      }

      const usageDate = taipeiDate(entry.timestamp);
      byId.set(message.id, usageDate ? { usageDate, model: message.model, ...counts } : null);
    }
  }
  return [...byId.values()].filter(
    (r) => r && r.inputTokens + r.outputTokens + r.cacheWriteTokens + r.cacheReadTokens > 0
  );
}

/** Sums records per Taipei date + model, sorted by date then model. */
function sumByDateAndModel(records) {
  const groups = new Map();
  for (const r of records) {
    const key = JSON.stringify([r.usageDate, r.model]);
    const item = groups.get(key);
    if (!item) {
      groups.set(key, { ...r });
      continue;
    }
    item.inputTokens += r.inputTokens;
    item.outputTokens += r.outputTokens;
    item.cacheWriteTokens += r.cacheWriteTokens;
    item.cacheWrite1hTokens += r.cacheWrite1hTokens;
    item.cacheReadTokens += r.cacheReadTokens;
  }
  return [...groups.values()].sort(
    (a, b) => a.usageDate.localeCompare(b.usageDate) || a.model.localeCompare(b.model)
  );
}

/**
 * The report for one session, or null when the session used no tokens.
 * Throws when the main transcript can't be read; an unreadable subagent file is skipped.
 */
function buildReport({ sessionId, userId, project, transcriptPath }) {
  const [main, ...subagents] = transcriptFiles(transcriptPath, sessionId);
  const texts = [fs.readFileSync(main, 'utf8')];
  for (const file of subagents) {
    try {
      texts.push(fs.readFileSync(file, 'utf8'));
    } catch {
      // a subagent file that vanished or is locked: report the rest
    }
  }
  const items = sumByDateAndModel(usageRecords(texts));
  if (items.length === 0) return null;
  return { sessionId, userId, project, items };
}

module.exports = { buildReport };
