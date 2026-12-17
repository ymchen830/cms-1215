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

const count = (n) => (Number.isFinite(n) && n > 0 ? n : 0);

/**
 * One usage record per API response. A response is written as several consecutive lines
 * (one per content block) sharing message.id and an identical usage object, so the first
 * line wins, which also fixes the date of a response that straddles Taipei midnight.
 */
function usageRecords(jsonlTexts) {
  const seen = new Set();
  const records = [];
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
      if (seen.has(message.id)) continue;
      seen.add(message.id);

      const usageDate = taipeiDate(entry.timestamp);
      if (!usageDate) continue;
      const record = {
        usageDate,
        model: message.model,
        inputTokens: count(usage.input_tokens),
        outputTokens: count(usage.output_tokens),
        cacheWriteTokens: count(usage.cache_creation_input_tokens),
        cacheWrite1hTokens: count(usage.cache_creation && usage.cache_creation.ephemeral_1h_input_tokens),
        cacheReadTokens: count(usage.cache_read_input_tokens),
      };
      if (record.inputTokens + record.outputTokens + record.cacheWriteTokens + record.cacheReadTokens === 0) continue;
      records.push(record);
    }
  }
  return records;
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
