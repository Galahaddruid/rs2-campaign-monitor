local paths = require("rs2_common_paths")
-- Read-only game queries. Invoked manually on the game thread by F7.
return function()
    local output = paths.win64 .. "/RS2-quests.json"
    local function quote(value)
        local escaped = tostring(value):gsub('[%z\1-\31\\"]', function(c)
            if c == '\\' then return '\\\\' end
            if c == '"' then return '\\"' end
            return string.format('\\u%04x', string.byte(c))
        end)
        return '"' .. escaped .. '"'
    end
    local systems = FindAllOf("G01QuestSubsystem") or {}
    local subsystem, count = nil, 0
    for _, object in ipairs(systems) do
        if object:IsValid() and not object:GetFullName():find("Default__", 1, true) then
            subsystem, count = object, count + 1
        end
    end
    assert(count == 1, "Load a save first; expected exactly one quest subsystem")
    local cores = subsystem.Cores
    assert(cores:GetArrayNum() <= 2048, "Unexpected quest count")
    local rows = {}
    cores:ForEach(function(_, entry)
        local core = entry:get()
        local fields, errors = {}, {}
        local function field(name, callback)
            local ok, value = pcall(callback)
            if ok and (type(value) == "string" or type(value) == "number") then
                fields[#fields+1] = quote(name) .. ":" .. (type(value) == "number" and tostring(value) or quote(value))
            else
                fields[#fields+1] = quote(name) .. ":null"
                errors[#errors+1] = quote(name .. ": " .. tostring(value))
            end
        end
        field("questId", function() return core:GetQuestID():ToString() end)
        field("internalTitle", function() return core:GetQuestNameTextID():ToString() end)
        field("currentStepIndex", function() return core:GetSectionIndex() end)
        field("currentStepId", function() return core:GetBasisParameter().MQuestAssets:GetSectionName(core:GetSectionIndex()):ToString() end)
        field("takeoverPolicy", function()
            return StaticFindObject("/Script/GameBaseSystem.EQuestTakeoverOperation"):GetNameByValue(core:GetBasisParameter().TakeoverOperation):ToString()
        end)
        field("sectionTable", function() return core:GetBasisParameter().MQuestAssets.SectionTable:GetFullName() end)
        fields[#fields+1] = '"errors":[' .. table.concat(errors, ',') .. ']'
        rows[#rows+1] = '{' .. table.concat(fields, ',') .. '}'
    end)
    local json = '{"schemaVersion":1,"source":"G01QuestSubsystem.Cores","scope":"runtime quest records, not all static table columns","capturedAtUtc":' ..
        quote(os.date('!%Y-%m-%dT%H:%M:%SZ')) .. ',"observedCoreCount":' .. cores:GetArrayNum() ..
        ',"exportedCount":' .. #rows .. ',"quests":[' .. table.concat(rows, ',\n') .. ']}'
    local file = assert(io.open(output, "wb"))
    local ok, err = file:write(json)
    local closed, closeError = file:close()
    assert(ok, err)
    assert(closed, closeError)
    print("[RS2Probe] Quest export completed: " .. #rows .. " records -> " .. output .. "\n")
    dofile(paths.scripts .. "/rs2_export_investigation.lua")()
end
