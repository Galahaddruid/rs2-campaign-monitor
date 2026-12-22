local paths = require("rs2_paths")
-- Keep expensive quest table diagnostics out of normal F6 captures.
local verboseManual = false
local pending = false
local automatic = false
local captureLines, completedCapture = nil, nil
local objectPaths, questPaths, titles = {}, {}, {}
-- Cache strings only. Resolve fresh wrappers on the game thread each time.
local function objectPath(object)
    return object:GetFullName():match("^[^ ]+ (.+)$")
end
local function resolveUnique(className)
    if objectPaths[className] then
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
        objectPaths[className] = objectPath(found)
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
-- EG01GameDifficultyType from the game dump. Preserve the raw code, not a UI label.
local difficultyCodes = { CASUAL=0, NORMAL=1, HARD=2, VERYHARD=3, ROMANCING=4 }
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
                    local export = dofile(paths.scripts .. "/export-quests.lua")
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
    -- LastTargetQuestID can survive completion. Only resolve a currently tracked ID.
    local data = subsystem.Data
    local tracked = data.TargetQuestIDs
    local lastId = data.LastTargetQuestID:ToString()
    if lastId ~= "None" and lastId ~= "" then log("QuestLastTargetId = " .. lastId) end
    if tracked:GetArrayNum() > 256 then log("QuestStatus = target-unresolved"); return end
    local wanted
    tracked:ForEach(function(_, entry)
        local id = entry:get():ToString()
        if id ~= "None" and id ~= "" then
            log("QuestTrackedId = " .. id)
            if not wanted or id == lastId then wanted = id end
        end
    end)
    if not wanted then log("QuestStatus = no-tracked-quest"); return end
    local core = subsystem.LastTargetQuestCore
    if not core or not core:IsValid() or core:GetQuestID():ToString() ~= wanted then
        local matched, matches = nil, 0
        local cores = subsystem.Cores
        read("QuestCoreCount", function() return cores:GetArrayNum() end)
        if questPaths[wanted] then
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
                    end
                    if verboseManual and not automatic and listed < 80 then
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
            questPaths[wanted] = objectPath(core)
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
        if titles[questId] then return titles[questId] end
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
                if title:match("^%s*$") or title:find("<MISSING STRING TABLE ENTRY>", 1, true) then
                    titles[questId] = nil
                    error("Title translation unavailable")
                end
                titles[questId] = title
                return title
            end
        end
        error("Text subsystem unavailable")
    end)
    read("QuestStepIndex", function() return core:GetSectionIndex() end)
    if automatic or not verboseManual then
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
local function capture()
    log("--- capture " .. os.date("%H:%M:%S") .. " ---")
    log("CaptureMode = " .. (automatic and "automatic" or "manual"))
    local manager = resolveUnique("BP_GamePlayDataManager_C")
    if not manager then
        objectPaths, questPaths, titles = {}, {}, {}
        log("Expected one valid manager. Load a save and wait for the map.")
        log("--- end capture ---")
        return
    end
    local ok, accessor = pcall(function() return manager.GamePlayDataManagerAccessor end)
    if ok and accessor and accessor:IsValid() then
        log("Accessor: " .. accessor:GetFullName())
        read("PeriodBattleCount", function() return accessor:GetPeriodBattleCount() end)
        read("TotalBattleCount", function() return accessor:GetTotalBattleCount() end)
        read("TotalBattleWinCount", function() return accessor:GetTotalBattleWinCount() end)
        read("TotalBattleEscapeCount", function() return accessor:GetTotalBattleEscapeCount() end)
        read("TotalBattleLoseCount", function() return accessor:GetTotalBattleLoseCount() end)
        read("EnemyForcePoint", function() return accessor:GetEnemyForcePoint() end)
        read("EnemyForceLevel", function() return accessor:GetEnemyForceLevel() end)
        read("GameDifficultyType", function()
            local value = accessor:GetGameDifficultyType()
            if type(value) == "string" then
                return tonumber(value) or difficultyCodes[value:gsub("^EG01GameDifficultyType::", "")] or value
            end
            return value
        end)
        read("MinEnemyForceLevel", function() return accessor:GetMinEnemyForceLevel() end)
        read("MaxEnemyForceLevel", function() return accessor:GetMaxEnemyForceLevel() end)
        read("CurrentLevelEnemyForcePoint", function() return accessor:GetCurrentLevelEnemyForcePoint() end)
        read("NextLevelEnemyForcePoint", function() return accessor:GetNextLevelEnemyForcePoint() end)
        read("MaxEnemyForcePoint", function() return accessor:GetMaxEnemyForcePoint() end)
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
        read("YearsCount", function() return period:GetYearsCount() end)
        read("GenerationCount", function()
            local out = {}
            local result = period:GetGenerationCount(out)
            local value = out.OutGenerationCount or result
            if type(value) ~= "number" and not automatic then
                for key, field in pairs(out) do
                    log("Generation output: " .. tostring(key) .. " (" .. type(field) .. ")")
                end
            end
            return value
        end)
    else
        log("Period accessor unavailable")
    end
    -- A quest lookup error must not discard the validated battle/JP capture.
    local questOk, questError = pcall(captureQuest)
    if not questOk then log("Quest ERROR: " .. tostring(questError)) end
    log("--- end capture ---")
end
local function bufferedCapture(isAutomatic)
    automatic = isAutomatic
    captureLines = {}
    local ok, err = pcall(capture)
    if not ok then
        objectPaths, questPaths, titles = {}, {}, {}
        log("Capture ERROR: " .. tostring(err))
    end
    completedCapture = table.concat(captureLines)
    captureLines = nil
    automatic = false
end
local manualRequests = 0
local manualCapture
if IsKeyBindRegistered(Key.F6) then
    log("F6 already registered. Probe not bound.")
else
    manualCapture = function()
        if completedCapture then print(completedCapture); completedCapture = nil end
        pending = true
        local ok, err = pcall(function()
            ExecuteInGameThread(function()
                bufferedCapture(false)
                pending = false
            end)
        end)
        if not ok then pending = false; log("Queue ERROR: " .. tostring(err)) end
    end
    RegisterKeyBind(Key.F6, function()
        if pending then
            manualRequests = manualRequests + 1
        else
            manualCapture()
        end
    end)
    log("READY v13 - lightweight manual and automatic captures.")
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
    if manualRequests > 0 and not pending then
        manualRequests = manualRequests - 1
        manualCapture()
        return false
    end
    local interval = automaticSettings()
    if not interval then
        elapsed = 0
        return false
    end
    elapsed = elapsed + 100
    if pending or elapsed < interval then return false end
    elapsed = 0
    pending = true
    local queued, failure = pcall(function()
        ExecuteInGameThread(function()
            if automaticSettings() then
                bufferedCapture(true)
            end
            pending = false
        end)
    end)
    if not queued then pending = false; log("Automatic queue ERROR: " .. tostring(failure)) end
    return false
end)
