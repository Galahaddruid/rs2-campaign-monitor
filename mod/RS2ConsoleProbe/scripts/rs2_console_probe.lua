local paths = require("rs2_common_paths")
-- F6 diagnostics plus opt-in, reduced automatic captures. No game setters.
local pending = false
local automatic = false
local captureLines, completedCapture = nil, nil
local previousAutoStart, previousAutoInterval = nil, nil
local objectPaths, questPaths, titles = {}, {}, {}
-- Cache strings only. Resolve fresh wrappers on the game thread each time.
local function objectPath(object)
    return object:GetFullName():match("^[^ ]+ (.+)$")
end
local function resolveUnique(className)
    if automatic and objectPaths[className] then
        local object = StaticFindObject(objectPaths[className])
        if object and object:IsValid() then return object end
        objectPaths[className] = nil
        questPaths, titles = {}, {}
        if className == "BP_GamePlayDataManager_C" then objectPaths = {} end
    end
    local found, count = nil, 0
    for _, object in ipairs(FindAllOf(className) or {}) do
        if object:IsValid() and not object:GetFullName():find("Default__", 1, true) then
            found, count = object, count + 1
        end
    end
    if count == 1 then
        if automatic then objectPaths[className] = objectPath(found) end
        return found
    end
    return nil
end
local controlPath = paths.win64 .. "/RS2-auto-capture.txt"
local function automaticSettings()
    local file = io.open(controlPath, "rb")
    if not file then return nil end
    local text = file:read(128) or ""
    file:close()
    local interval, expires = text:match("^v1 (%d+) (%d+)%s*$")
    interval, expires = tonumber(interval), tonumber(expires)
    if not interval or interval < 100 or interval > 60000 or not expires or
        expires < os.time() or expires > os.time() + 10 then return nil end
    return interval
end
local function log(text)
    local line = "[RS2Probe] " .. tostring(text) .. "\n"
    if captureLines then captureLines[#captureLines + 1] = line else print(line) end
end
local function read(label, callback)
    local ok, value = pcall(callback)
    if not ok then log(label .. " ERROR: " .. tostring(value)); return end
    if type(value) ~= "number" then
        log(label .. " UNEXPECTED: " .. tostring(value) .. " (" .. type(value) .. ")")
        return
    end
    log(label .. " = " .. tostring(value))
end
-- Reload only the dedicated exporter on each manual request, allowing fixes
-- to that file without restarting the game after this binding is installed.
if not IsKeyBindRegistered(Key.F7) then
    RegisterKeyBind(Key.F7, function()
        if pending then return end
        pending = true
        local queued, queueError = pcall(function()
            ExecuteInGameThread(function()
                local ok, err = pcall(function()
                    local export = dofile(paths.scripts .. "/rs2_export_quests.lua")
                    export()
                end)
                pending = false
                if not ok then log("Quest export ERROR: " .. tostring(err)) end
            end)
        end)
        if not queued then pending = false; log("Quest export queue ERROR: " .. tostring(queueError)) end
    end)
    log("F7 quest JSON export registered")
end
local function readText(label, callback)
    local ok, value = pcall(callback)
    if ok and value ~= nil then
        log(label .. " = " .. tostring(value):gsub("[\r\n]", " "))
    else
        log(label .. " ERROR: " .. tostring(value))
    end
end
local function eachValue(values, limit, callback)
    if type(values) == "table" then
        if #values > limit then error("Array exceeds diagnostic limit") end
        for index, value in ipairs(values) do callback(index, value) end
    else
        if values:GetArrayNum() > limit then error("Array exceeds diagnostic limit") end
        values:ForEach(function(index, entry) callback(index, entry:get()) end)
    end
end
local function asText(value)
    if type(value) == "string" then return value end
    local ok, kind = pcall(function() return value:type() end)
    if ok and (kind == "RemoteUnrealParam" or kind == "LocalUnrealParam") then
        return asText(value:get())
    end
    return value:ToString()
end
local function captureQuest()
    -- Resolve anew on each keypress: objects may change after loading a save.
    local subsystem = resolveUnique("G01QuestSubsystem")
    if not subsystem then log("QuestStatus = subsystem-unavailable"); return end
    local core = subsystem.LastTargetQuestCore
    if not core or not core:IsValid() then
        log("QuestDiagnostic = LastTargetQuestCore empty; resolving saved target IDs")
        local data = subsystem.Data
        local lastId = data.LastTargetQuestID:ToString()
        readText("QuestLastTargetId", function() return lastId end)
        local targets = {}
        local targetCount = 0
        local targetId = nil
        if data.TargetQuestIDs:GetArrayNum() <= 256 then
            data.TargetQuestIDs:ForEach(function(_, entry)
                local id = entry:get():ToString()
                readText("QuestTrackedId", function() return id end)
                if id ~= "None" and id ~= "" and not targets[id] then
                    targets[id] = true
                    targetCount = targetCount + 1
                    targetId = id
                end
            end)
        end
        -- Prefer an explicit last target; otherwise require exactly one tracked ID.
        local wanted = lastId ~= "None" and lastId ~= "" and lastId or
            (targetCount == 1 and targetId or nil)
        local matched, matches = nil, 0
        local cores = subsystem.Cores
        read("QuestCoreCount", function() return cores:GetArrayNum() end)
        if automatic and wanted and questPaths[wanted] then
            local cached = StaticFindObject(questPaths[wanted])
            if cached and cached:IsValid() and cached:GetQuestID():ToString() == wanted then
                matched, matches = cached, 1
            else questPaths[wanted] = nil end
        end
        if matches == 0 and cores:GetArrayNum() <= 2048 then
            local listed = 0
            cores:ForEach(function(_, entry)
                local candidate = entry:get()
                if candidate and candidate:IsValid() then
                    local id = candidate:GetQuestID():ToString()
                    if id == wanted then
                        matched, matches = candidate, matches + 1
                        if automatic then questPaths[wanted] = objectPath(candidate) end
                    end
                    if not automatic and listed < 80 then
                        listed = listed + 1
                        readText("QuestCandidate", function()
                            return id .. " | titleId=" .. candidate:GetQuestNameTextID():ToString() ..
                                " | step=" .. tostring(candidate:GetSectionIndex())
                        end)
                    end
                end
            end)
        end
        if matches == 1 then
            core = matched
            log("QuestSource = saved-target-id")
        else
            log("QuestStatus = target-unresolved")
            return
        end
    end
    log("QuestStatus = captured")
    readText("QuestId", function() return core:GetQuestID():ToString() end)
    readText("QuestTitleId", function() return core:GetQuestNameTextID():ToString() end)
    readText("QuestTitleLocalized", function()
        local questId = core:GetQuestID():ToString()
        if automatic and titles[questId] then return titles[questId] end
        local system = resolveUnique("G01TextSubsystem")
        local systems = system and {system} or {}
        for _, system in ipairs(systems) do
            if system:IsValid() and not system:GetFullName():find("Default__", 1, true) then
                local tableObject = system.Helper.LocGameText
                local path = tableObject:GetFullName():match("^[^ ]+ (.+)$")
                local strings = StaticFindObject("/Script/Engine.Default__KismetStringTableLibrary")
                local texts = StaticFindObject("/Script/Engine.Default__KismetTextLibrary")
                local key = "propername_mn_" .. core:GetQuestID():ToString():lower()
                if not strings:IsRegisteredTableEntry(FName(path), key) then
                    error("Title key not registered in " .. path)
                end
                local title = texts:TextFromStringTable(FName(path), key):ToString()
                if automatic then titles[questId] = title end
                return title
            end
        end
        error("Text subsystem unavailable")
    end)
    read("QuestStepIndex", function() return core:GetSectionIndex() end)
    if automatic then
        local asset = core:GetBasisParameter().MQuestAssets
        if asset and asset:IsValid() then
            readText("QuestStepId", function() return asset:GetSectionName(core:GetSectionIndex()):ToString() end)
        end
        return
    end
    -- Diagnostic metadata only: NextSection is not a promised future reward.
    read("QuestNextSection", function() return core:GetNextSection() end)
    local basis = core:GetBasisParameter()
    readText("QuestTakeoverRaw", function() return basis.TakeoverOperation end)
    readText("QuestTakeoverName", function()
        return StaticFindObject("/Script/GameBaseSystem.EQuestTakeoverOperation"):GetNameByValue(basis.TakeoverOperation):ToString()
    end)
    local asset = basis.MQuestAssets
    if asset and asset:IsValid() then
        readText("QuestAsset", function() return asset:GetFullName() end)
        readText("QuestStepId", function() return asset:GetSectionName(core:GetSectionIndex()):ToString() end)
        readText("QuestSectionTable", function() return asset.SectionTable:GetFullName() end)
        -- Export reflected columns for analysis. These are not yet reward predictions.
        local exported = 0
        local function column(tableObject, columnName)
            local ok, err = pcall(function()
                if not tableObject or not tableObject:IsValid() then return end
                local library = StaticFindObject("/Script/Engine.Default__DataTableFunctionLibrary")
                local values = library:GetDataTableColumnAsString(tableObject, FName(columnName))
                log("QuestColumnBegin = " .. tableObject:GetFullName() .. " | " .. columnName)
                eachValue(values, 2048, function(index, value)
                    if exported >= 256 then return end
                    exported = exported + 1
                    readText("QuestColumnValue", function()
                        local text = asText(value)
                        return tostring(index) .. " | " .. text:sub(1, 180)
                    end)
                end)
                if exported >= 256 then log("QuestColumnLimit = output may be incomplete") end
                log("QuestColumnEnd = " .. columnName)
            end)
            if not ok then log("QuestColumn ERROR: " .. tostring(err)) end
        end
        for _, name in ipairs({"MSectionName", "MSectionIndex", "MDescription"}) do column(asset.SectionTable, name) end
        local eventPoints = StaticFindObject("/Game/Main/GamePlayData/Data/DT_EventPointInfo.DT_EventPointInfo")
        for _, name in ipairs({"Point", "Comment"}) do column(eventPoints, name) end
        local triggers = StaticFindObject("/Game/Main/Period/Data/DT_EventTriggerInfoTable.DT_EventTriggerInfoTable")
        for _, name in ipairs({"MJumpPoint", "MJumpType", "MComment"}) do column(triggers, name) end
        for _, enumPath in ipairs({"/Script/GameBaseSystem.EQuestTakeoverOperation", "/Script/RS2re.EG01QStackPeriodJumpType"}) do
            local enum = StaticFindObject(enumPath)
            if enum and enum:IsValid() then
                enum:ForEachName(function(name, value) log("QuestEnum = " .. name:ToString() .. " | " .. value) end)
            end
        end
        local questId = core:GetQuestID():ToString():lower()
        for _, className in ipairs({"G01QuestStackAddEventPoint", "G01QuestStackAddYears"}) do
            local actions = FindAllOf(className) or {}
            local emitted = 0
            for _, action in ipairs(actions) do
                if action:IsValid() and emitted < 32 then
                    local path = action:GetFullName()
                    if path:lower():find(questId, 1, true) then
                        emitted = emitted + 1
                        readText("QuestAction", function()
                            if className == "G01QuestStackAddEventPoint" then
                                return path .. " | event=" .. action.EventPointID.SelectedValue:ToString() ..
                                    " | jumpType=" .. tostring(action.PeriodJumpType)
                            end
                            return path .. " | years=" .. tostring(action.YearsCount) ..
                                " | force=" .. tostring(action.bIsForcePeriodJump)
                        end)
                    end
                end
            end
            log("QuestActionMatches = " .. className .. " | " .. emitted)
        end
    end
end
local function capture(interval)
    local started = automatic and os.clock() or nil
    log("--- capture " .. os.date("%H:%M:%S") .. " ---")
    log("CaptureMode = " .. (automatic and "automatic" or "manual"))

    if automatic then
        if started >= 0 and previousAutoStart and
            started >= previousAutoStart and previousAutoInterval == interval then
            log("CaptureIntervalMs = " ..
                math.floor((started - previousAutoStart) * 1000 + 0.5))
        end
        previousAutoStart = started >= 0 and started or nil
        previousAutoInterval = interval
    end

    local resolved = automatic and resolveUnique("BP_GamePlayDataManager_C") or nil
    local candidates = automatic and (resolved and {resolved} or {}) or (FindAllOf("BP_GamePlayDataManager_C") or {})
    local manager = nil
    local count = 0
    for _, object in ipairs(candidates) do
        if object:IsValid() then
            local name = object:GetFullName()
            if not name:find("Default__", 1, true) then
                count = count + 1
                manager = object
                log("Candidate: " .. name)
            end
        end
    end
    if count ~= 1 then
        if automatic then objectPaths, questPaths, titles = {}, {}, {} end
        log("Expected one manager, found " .. count .. ". Load a save and wait for the map.")
        log("--- end capture ---")
        return
    end
    local ok, accessor = pcall(function() return manager.GamePlayDataManagerAccessor end)
    if ok and accessor and accessor:IsValid() then
        log("Accessor: " .. accessor:GetFullName())
        read("PeriodBattleCount", function() return accessor:GetPeriodBattleCount() end)
        read("TotalBattleCount", function() return accessor:GetTotalBattleCount() end)
    else
        log("Accessor unavailable: " .. tostring(accessor))
    end
    -- Concrete accessor getters confirmed in UE4SS_ObjectDump.txt.
    -- Keep original names: equivalence to campaign EP is not yet validated.
    local period = manager.PeriodManagerAccessor
    if period and period:IsValid() then
        log("Period accessor: " .. period:GetFullName())
        read("CurrentJumpPoint", function() return period:GetCurrentJumpPoint() end)
        read("PreJumpPoint", function() return period:GetPreJumpPoint() end)
        read("TotalJumpPoint", function() return period:GetTotalJumpPoint() end)
    else
        log("Period accessor unavailable")
    end
    -- A quest lookup error must not discard the validated battle/JP capture.
    local questOk, questError = pcall(captureQuest)
    if not questOk then log("Quest ERROR: " .. tostring(questError)) end
    log("--- end capture ---")
end
if IsKeyBindRegistered(Key.F6) then
    log("F6 already registered. Probe not bound.")
else
    RegisterKeyBind(Key.F6, function()
        if pending then log("Capture already pending."); return end
        pending = true
        local ok, err = pcall(function()
            ExecuteInGameThread(function()
                local success, failure = pcall(capture)
                pending = false
                if not success then log("Capture ERROR: " .. tostring(failure)) end
            end)
        end)
        if not ok then pending = false; log("Queue ERROR: " .. tostring(err)) end
    end)
    log("READY v10 - measured automatic capture intervals.")
end

-- No UObject is retained between samples. The lease expires if the monitor exits.
local elapsed = 0
LoopAsync(100, function()
    -- Console/file output happens on the asynchronous loop, not the game thread.
    if completedCapture then
        local output = completedCapture
        completedCapture = nil
        print(output)
    end
    local interval = automaticSettings()
    if interval ~= previousAutoInterval then
        previousAutoStart = nil
    end
    if not interval then
        elapsed = 0
        if not pending then objectPaths, questPaths, titles = {}, {}, {} end
        return false
    end
    elapsed = elapsed + 100
    if pending or elapsed < interval then return false end
    elapsed = 0
    pending = true
    local queued, failure = pcall(function()
        ExecuteInGameThread(function()
            local activeInterval = automaticSettings()
            if activeInterval then
                automatic = true
                captureLines = {}
                local ok, err = pcall(capture, activeInterval)
                if not ok then
                    previousAutoStart = nil
                    objectPaths, questPaths, titles = {}, {}, {}
                    log("Automatic capture ERROR: " .. tostring(err))
                end
                completedCapture = table.concat(captureLines)
                captureLines = nil
                automatic = false
            else
                previousAutoStart = nil
            end
            pending = false
        end)
    end)
    if not queued then
        pending = false
        previousAutoStart = nil
        log("Automatic queue ERROR: " .. tostring(failure))
    end
    return false
end)
