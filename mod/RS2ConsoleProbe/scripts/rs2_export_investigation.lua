local paths = require("rs2_common_paths")
return function()
    local function quote(value)
        return '"' .. tostring(value):gsub('[%z\1-\31\\"]', function(c)
            if c == '\\' then return '\\\\' end
            if c == '"' then return '\\"' end
            return string.format('\\u%04x', string.byte(c))
        end) .. '"'
    end
    -- Preserve Lua wrapper tables instead of assuming every element is FString.
    local function encode(value, depth)
        depth = depth or 0
        if value == nil then return 'null' end
        local kind = type(value)
        if kind == 'string' then return quote(value) end
        if kind == 'number' or kind == 'boolean' then return tostring(value) end
        if depth > 6 then return '{"error":"depth limit"}' end
        if kind == 'table' then
            local items, count = {}, 0
            for key, item in pairs(value) do
                count = count + 1
                if count > 10000 then error('Diagnostic table limit exceeded') end
                items[#items+1] = quote(key) .. ':' .. encode(item, depth+1)
            end
            return '{' .. table.concat(items, ',') .. '}'
        end
        local typeOk, unrealType = pcall(function() return value:type() end)
        if typeOk and (unrealType == 'RemoteUnrealParam' or unrealType == 'LocalUnrealParam') then
            local getOk, underlying = pcall(function() return value:get() end)
            if getOk then return encode(underlying, depth+1) end
            return '{"error":' .. quote(underlying) .. '}'
        end
        local ok, text = pcall(function() return value:ToString() end)
        if ok and type(text) == 'string' then return quote(text) end
        return '{"unconvertedType":' .. quote(kind) .. ',"representation":' .. quote(tostring(value)) .. ',"error":' .. quote(text) .. '}'
    end
    local library = StaticFindObject('/Script/Engine.Default__DataTableFunctionLibrary')
    local results = {}
    local function eachArray(array, callback)
        if type(array) == 'table' then
            for index, value in ipairs(array) do callback(index, value) end
        else
            assert(array:GetArrayNum() <= 10000, 'Unexpected array size')
            array:ForEach(function(index, entry) callback(index, entry:get()) end)
        end
    end
    local function extract(path, columns)
        local fields = {'"path":' .. quote(path)}
        local object = StaticFindObject(path)
        if not object or not object:IsValid() then
            fields[#fields+1] = '"error":"table not loaded"'
        else
            fields[#fields+1] = '"rowStruct":' .. quote(object.RowStruct:GetFullName())
            local namesOk, names = pcall(function() return encode(library:GetDataTableRowNames(object)) end)
            fields[#fields+1] = '"rowNames":' .. (namesOk and names or '{"error":' .. quote(names) .. '}')
            for _, column in ipairs(columns) do
                local ok, result = pcall(function()
                    return encode(library:GetDataTableColumnAsString(object, FName(column)))
                end)
                fields[#fields+1] = quote(column) .. ':' .. (ok and result or '{"error":' .. quote(result) .. '}')
            end
        end
        results[#results+1] = '{' .. table.concat(fields, ',') .. '}'
    end
    extract('/Game/Main/Quest/Data/DT_QuestListImportData.DT_QuestListImportData', {'QuestName','PlaceName','Comment'})
    extract('/Game/Main/Quest/Data/DT_AllQuestParam.DT_AllQuestParam', {'MQuestID','MQuestName','MQuestAssets'})
    extract('/Game/Main/GamePlayData/Data/DT_EventPointInfo.DT_EventPointInfo', {'Point','Comment'})
    extract('/Game/Main/Period/Data/DT_EventTriggerInfoTable.DT_EventTriggerInfoTable', {'MJumpPoint','MJumpType','MComment'})
    for _, id in ipairs({'Mq0200','Mq0210','Mq0300'}) do
        local prefix = '/Game/Prop/Quest/Assets/MainQuest/' .. id .. '/DT_' .. id
        extract(prefix .. '_SectionData.DT_' .. id .. '_SectionData', {'MNextGoalTextID','NextGoalText','MDescription'})
        extract(prefix .. '_ChronicleData.DT_' .. id .. '_ChronicleData', {'QuestID','TextID','Text','UsePlace','Comment'})
    end
    local flowDiagnostics = {}
    local flowOk, flowError = pcall(function()
        local systems = FindAllOf('G01QuestSubsystem') or {}
        local subsystem = nil
        for _, object in ipairs(systems) do
            if object:IsValid() and not object:GetFullName():find('Default__', 1, true) then subsystem = object end
        end
        assert(subsystem, 'quest subsystem unavailable')
        local wanted = {Mq0200=true, Mq0210=true, Mq0300=true}
        eachArray(subsystem.Cores, function(_, core)
            if not core or not core:IsValid() then return end
            local id = core:GetQuestID():ToString()
            if not wanted[id] then return end
            local fields = {'"questId":' .. quote(id)}
            local function capture(name, callback)
                local ok, value = pcall(callback)
                fields[#fields+1] = quote(name) .. ':' .. (ok and encode(value) or '{"error":' .. quote(value) .. '}')
            end
            local softClass = core:GetQuestClass()
            capture('softClass', function() return softClass end)
            local classObject = nil
            capture('resolvedClass', function()
                local library = StaticFindObject('/Script/Engine.Default__KismetSystemLibrary')
                classObject = library:Conv_SoftClassReferenceToClass(softClass)
                if (not classObject or not classObject:IsValid()) then classObject = LoadAsset(softClass:ToString()) end
                assert(classObject and classObject:IsValid(), 'class unresolved')
                return classObject:GetFullName()
            end)
            local cdo = nil
            capture('cdo', function()
                cdo = classObject:GetCDO()
                return cdo:GetFullName()
            end)
            local functionNames = {}
            if classObject and classObject:IsValid() then
                local ok, err = pcall(function()
                    classObject:ForEachFunction(function(func)
                        if #functionNames < 512 then functionNames[#functionNames+1] = quote(func:GetFName():ToString()) end
                    end)
                end)
                if not ok then functionNames[#functionNames+1] = quote('ERROR: ' .. tostring(err)) end
            end
            fields[#fields+1] = '"functions":[' .. table.concat(functionNames, ',') .. ']'
            local actions = {}
            local function inspectAction(section, flow, action)
                if not action or not action:IsValid() then return end
                local fullName = action:GetFullName()
                local details = {'"section":' .. quote(section), '"flow":' .. tostring(flow), '"object":' .. quote(fullName)}
                if fullName:find('G01QuestStackAddEventPoint', 1, true) then
                    local eventId = action.EventPointID.SelectedValue:ToString()
                    details[#details+1] = '"eventPointId":' .. quote(eventId)
                    details[#details+1] = '"periodJumpType":' .. tostring(action.PeriodJumpType)
                elseif fullName:find('G01QuestStackAddYears', 1, true) then
                    details[#details+1] = '"years":' .. tostring(action.YearsCount)
                    details[#details+1] = '"forcePeriodJump":' .. tostring(action.bIsForcePeriodJump)
                elseif fullName:find('G01QuestStackRecordEventInfo', 1, true) then
                    local ids = {}
                    eachArray(action.EventTriggerIdList, function(_, item) ids[#ids+1] = quote(item.SelectedValue:ToString()) end)
                    details[#details+1] = '"eventTriggerIds":[' .. table.concat(ids, ',') .. ']'
                end
                actions[#actions+1] = '{' .. table.concat(details, ',') .. '}'
            end
            if cdo and cdo:IsValid() then
                eachArray(cdo.SectionStackAsQA, function(_, action) inspectAction('SectionStackAsQA', -1, action) end)
                local flows = cdo.SectionFlow.MFlowData
                eachArray(flows, function(flowIndex, flow)
                    eachArray(flow.MStackObjects, function(_, action)
                        inspectAction('SectionFlow', flowIndex, action)
                    end)
                end)
            end
            local instanceNames = {}
            local instances = FindAllOf('BP_' .. id .. '_C') or {}
            for _, instance in ipairs(instances) do
                if instance:IsValid() and not instance:GetFullName():find('Default__', 1, true) then
                    local instanceName = instance:GetFullName()
                    instanceNames[#instanceNames+1] = quote(instanceName)
                    local ok, err = pcall(function()
                        eachArray(instance.SectionStackAsQA, function(_, action)
                            inspectAction('Runtime SectionStackAsQA | ' .. instanceName, -1, action)
                        end)
                        eachArray(instance.SectionFlow.MFlowData, function(flowIndex, flow)
                            eachArray(flow.MStackObjects, function(_, action)
                                inspectAction('Runtime SectionFlow | ' .. instanceName, flowIndex, action)
                            end)
                        end)
                    end)
                    if not ok then instanceNames[#instanceNames+1] = quote('ERROR: ' .. tostring(err)) end
                end
            end
            fields[#fields+1] = '"runtimeInstances":[' .. table.concat(instanceNames, ',') .. ']'
            fields[#fields+1] = '"actions":[' .. table.concat(actions, ',') .. ']'
            flowDiagnostics[#flowDiagnostics+1] = '{' .. table.concat(fields, ',') .. '}'
        end)
    end)
    local runtimeEventIds = {jump={}, event={}}
    local runtimeIdsOk, runtimeIdsError = pcall(function()
        local function collect(array, destination)
            eachArray(array, function(_, item)
                local value = item
                local ok, selected = pcall(function() return item.SelectedValue:ToString() end)
                if ok then value = selected end
                destination[#destination+1] = quote(type(value) == 'string' and value or tostring(value))
            end)
        end
        local periodSystems = FindAllOf('G01PeriodSubsystem') or {}
        local gameSystems = FindAllOf('G01GamePlayDataSubsystem') or {}
        local periodSystem, gameSystem = nil, nil
        for _, object in ipairs(periodSystems) do
            if object:IsValid() and not object:GetFullName():find('Default__', 1, true) then periodSystem = object end
        end
        for _, object in ipairs(gameSystems) do
            if object:IsValid() and not object:GetFullName():find('Default__', 1, true) then gameSystem = object end
        end
        assert(periodSystem, 'period subsystem unavailable')
        assert(gameSystem, 'gameplay data subsystem unavailable')
        collect(periodSystem.PeriodSaveData.EventTriggerIdList, runtimeEventIds.jump)
        collect(gameSystem.Data.IncomeEventList, runtimeEventIds.event)
    end)
    local output = paths.win64 .. "/RS2-quest-investigation.json"
    local localization = {}
    local localizationOk, localizationError = pcall(function()
        local strings = StaticFindObject('/Script/Engine.Default__KismetStringTableLibrary')
        local texts = StaticFindObject('/Script/Engine.Default__KismetTextLibrary')
        local tableId = FName('/Game/Main/Text/Data/LD_GameText.LD_GameText')
        local keys = strings:GetKeysFromStringTable(tableId)
        local function inspect(value)
            local ok, kind = pcall(function() return value:type() end)
            if ok and (kind == 'RemoteUnrealParam' or kind == 'LocalUnrealParam') then value = value:get() end
            local key = type(value) == 'string' and value or value:ToString()
            local lower = key:lower()
            if lower:find('mq0200', 1, true) or lower:find('mq0210', 1, true) or lower:find('mq0300', 1, true) then
                assert(#localization < 1000, 'Localization export limit')
                localization[#localization+1] = '{"key":' .. quote(key) .. ',"text":' ..
                    encode(texts:TextFromStringTable(tableId, key)) .. '}'
            end
        end
        if type(keys) == 'table' then
            for _, value in ipairs(keys) do inspect(value) end
        else
            keys:ForEach(function(_, entry) inspect(entry:get()) end)
        end
    end)
    local json = '{"schemaVersion":1,"capturedAtUtc":' .. quote(os.date('!%Y-%m-%dT%H:%M:%SZ')) ..
        ',"note":"Raw reflected columns; numeric object keys preserve Lua return indices. Empty columns may mean missing properties. Row identity and column alignment not yet validated. Localization uses the active game culture.","tables":[' .. table.concat(results, ',\n') ..
        '],"localization":[' .. table.concat(localization, ',') .. '],"localizationError":' ..
        (localizationOk and 'null' or quote(localizationError)) .. ',"flowDiagnostics":[' ..
        table.concat(flowDiagnostics, ',') .. '],"flowError":' .. (flowOk and 'null' or quote(flowError)) ..
        ',"runtimeEventIds":{"jump":[' .. table.concat(runtimeEventIds.jump, ',') .. '],"event":[' ..
        table.concat(runtimeEventIds.event, ',') .. ']},"runtimeIdsError":' ..
        (runtimeIdsOk and 'null' or quote(runtimeIdsError)) .. '}'
    local file = assert(io.open(output, 'wb'))
    local written, err = file:write(json)
    local closed, closeError = file:close()
    assert(written, err)
    assert(closed, closeError)
    print('[RS2Probe] Investigation export completed: ' .. #results .. ' tables -> ' .. output .. '\n')
end
