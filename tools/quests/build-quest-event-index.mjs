import { readFileSync, readdirSync, statSync, writeFileSync } from "node:fs";
import { basename, join } from "node:path";

const [root, outputPath] = process.argv.slice(2);
if (!root || !outputPath || process.argv.length !== 4) {
  throw new Error("usage: node build-quest-event-index.mjs research-root output.json");
}
const cfgRoot = join(root, "extracted-rs2-mainquests-cfg");
const eventTablePath = join(root, "extracted-rs2-tables", "DT_EventTriggerInfoTable.json");
const sectionTableRoot = join(root, "extracted-rs2-section-json");
const overridesPath = new URL("./quest-event-overrides.json", import.meta.url);
if (!statSync(sectionTableRoot).isDirectory()) throw new Error("Missing section tables");

function filesUnder(directory, suffix) {
  const result = [];
  for (const entry of readdirSync(directory)) {
    const path = join(directory, entry);
    if (statSync(path).isDirectory()) result.push(...filesUnder(path, suffix));
    else if (path.endsWith(suffix)) result.push(path);
  }
  return result;
}

function propertyValue(row, name) {
  return row?.Value?.find(property => property.Name === name)?.Value ?? null;
}

const tableAsset = JSON.parse(readFileSync(eventTablePath, "utf8"));
const tableRows = tableAsset.Exports.find(item => item.Table)?.Table?.Data ?? [];
const eventTable = Object.fromEntries(tableRows.map(row => [row.Name, {
  jumpPoints: propertyValue(row, "MJumpPoint"),
  jumpType: propertyValue(row, "MJumpType")?.split("::").at(-1) ?? null
}]));

function loadSections(questId) {
  try {
    const asset = JSON.parse(readFileSync(join(sectionTableRoot, `${questId}.json`), "utf8"));
    const rows = asset.Exports.find(item => item.Table)?.Table?.Data ?? [];
    return rows.map(row => ({
      id: row.Name,
      goalTextId: propertyValue(row, "MNextGoalTextID")
    }));
  } catch (error) {
    if (error.code !== "ENOENT") throw error;
    return [];
  }
}

function triggerFromSections(sections, enteringSection) {
  const targetIndex = sections.findIndex(section => section.id === enteringSection);
  if (targetIndex <= 0) return [];
  const result = [sections[targetIndex - 1].id];
  const goal = sections[targetIndex - 1].goalTextId;
  for (let index = targetIndex - 2; index >= 0 && goal && goal !== "None" && sections[index].goalTextId === goal; index--) {
    result.unshift(sections[index].id);
  }
  return result;
}

function parseBlocks(text) {
  const chunks = text.split(/^=== Block @ /m).slice(1);
  const blocks = new Map();
  for (const chunk of chunks) {
    const address = Number(chunk.match(/^(\d+)/)?.[1]);
    const successorsLine = chunk.match(/^\s*Successors:\s*(.*)$/m)?.[1] ?? "";
    const successors = [...successorsLine.matchAll(/\b(\d+)\b/g)].map(match => Number(match[1]));
    blocks.set(address, { address, successors, text: chunk });
  }
  return blocks;
}

function nearestEnteringSection(blocks, startAddress) {
  const predecessors = new Map();
  for (const block of blocks.values()) {
    for (const successor of block.successors) {
      if (!predecessors.has(successor)) predecessors.set(successor, []);
      predecessors.get(successor).push(block.address);
    }
  }
  const queue = [{ address: startAddress, distance: 0 }];
  const seen = new Set();
  while (queue.length) {
    const current = queue.shift();
    if (seen.has(current.address)) continue;
    seen.add(current.address);
    const block = blocks.get(current.address);
    const section = block?.text.match(/K2Node_Event_InBeginSection[\s\S]*?EX_NameConst\s+([^\s]+)/)?.[1];
    if (section) return { section, distance: current.distance };
    for (const address of predecessors.get(current.address) ?? []) {
      queue.push({ address, distance: current.distance + 1 });
    }
  }
  return { section: null, distance: null };
}

const quests = {};
for (const path of filesUnder(cfgRoot, ".txt")) {
  const text = readFileSync(path, "utf8");
  if (!text.includes("RecordEventInfo")) continue;
  const questId = basename(path, ".txt").replace(/^BP_/, "");
  const blocks = parseBlocks(text);
  const sections = loadSections(questId);
  const occurrences = [];
  for (const block of blocks.values()) {
    const pattern = /RecordEventInfo[\s\S]*?EX_NameConst\s+(EVT_[^\s]+)/g;
    for (const match of block.text.matchAll(pattern)) {
      const eventId = match[1];
      const location = nearestEnteringSection(blocks, block.address);
      occurrences.push({
        eventId,
        enteringSection: location.section,
        triggerFromSections: triggerFromSections(sections, location.section),
        jumpPoints: eventTable[eventId]?.jumpPoints ?? null,
        jumpType: eventTable[eventId]?.jumpType ?? null
      });
    }
  }
  const uniqueEvents = [...new Set(occurrences.map(item => item.eventId))];
  quests[questId] = {
    totalUniqueJumpPoints: uniqueEvents.reduce((total, id) => total + (eventTable[id]?.jumpPoints ?? 0), 0),
    events: occurrences
  };
}

if (!tableRows.length || !Object.keys(quests).length) throw new Error("Empty research inputs");
const overrides = JSON.parse(readFileSync(overridesPath, "utf8"));
for (const [questId, override] of Object.entries(overrides.quests)) {
  const { totalUniqueJumpPoints, totalNote, generationFailureNote, events } = override;
  quests[questId] = { totalUniqueJumpPoints, totalNote, generationFailureNote,
    events: events.map(({ eventId, enteringSection, triggerFromSections, jumpPoints, jumpType }) =>
      ({ eventId, enteringSection, triggerFromSections, jumpPoints, jumpType })) };
}

const output = {
  schemaVersion: 1,
  quests
};
writeFileSync(outputPath, `${JSON.stringify(output, null, 2)}\n`);
console.log(JSON.stringify({ quests: Object.keys(quests).length, events: Object.values(quests).reduce((n, q) => n + q.events.length, 0), outputPath }));
