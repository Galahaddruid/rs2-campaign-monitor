from pathlib import Path
from lupa import LuaRuntime

scripts = Path(__file__).resolve().parents[2] / 'mod' / 'RS2ConsoleProbe' / 'scripts'
lua = LuaRuntime()
paths_source=(scripts / 'rs2_paths.lua').read_text(encoding='utf-8-sig')
paths=lua.execute(paths_source, name='@X:/Games with spaces/Game/Binaries/Win64/Mods/RS2ConsoleProbe/scripts/rs2_paths.lua')
assert paths['win64']=='X:/Games with spaces/Game/Binaries/Win64'
for file in scripts.glob('*.lua'):
    lua.compile(file.read_text(encoding='utf-8-sig'))
lua.execute('package.preload["rs2_paths"] = function() return {win64="X:/Test/Game/Binaries/Win64", scripts="X:/Test/Game/Binaries/Win64/Mods/RS2ConsoleProbe/scripts"} end')
lua.execute(r'''
clock=1000; enabled=true; scans=0; coreReads=0; prints=0; inGame=false
os.time=function() return clock end
io.open=function() if not enabled then return nil end; return {read=function() return 'v1 500 1005\n' end, close=function() end} end
print=function(s) assert(not inGame, 'console output on game thread'); prints=prints+1; output=s end
Key={F6=6,F7=7}; keys={}
IsKeyBindRegistered=function() return false end
RegisterKeyBind=function(key,fn) keys[key]=fn end
LoopAsync=function(ms,fn) tick=fn end
ExecuteInGameThread=function(fn) assert(not queued); queued=fn end
function gameTick() if queued then local fn=queued; queued=nil; inGame=true; fn(); inGame=false end end
function cycle() for i=1,5 do tick(); gameTick() end; tick() end
function name(s) return {ToString=function() return s end} end
function obj(path) return {valid=true, IsValid=function(self) return self.valid end, GetFullName=function() return 'Class '..path end} end
manager=obj('/Manager'); accessor=obj('/Accessor'); period=obj('/Period')
accessor.GetPeriodBattleCount=function() return 24 end
accessor.GetTotalBattleCount=function() return 76 end
accessor.GetTotalBattleWinCount=function() return 65 end
accessor.GetTotalBattleLoseCount=function() return 0 end
accessor.GetTotalBattleEscapeCount=function() return 11 end
accessor.GetEnemyForcePoint=function() return 123 end
accessor.GetEnemyForceLevel=function() error("unavailable") end
accessor.GetCurrentLevelEnemyForcePoint=function() return 0 end
accessor.GetNextLevelEnemyForcePoint=function() return 150 end
accessor.GetMaxEnemyForcePoint=function() return 7100 end
accessor.GetGameDifficultyType=function() return 3 end
accessor.GetMinEnemyForceLevel=function() return 17 end
accessor.GetMaxEnemyForceLevel=function() return 32 end
period.GetYearsCount=function() return 1051 end
period.GetGenerationCount=function(_,out) out.OutGenerationCount=1 end
period.GetCurrentJumpPoint=function() return 8 end
period.GetPreJumpPoint=function() return 7 end
period.GetTotalJumpPoint=function() return 21 end
manager.GamePlayDataManagerAccessor=accessor; manager.PeriodManagerAccessor=period
asset=obj('/Asset'); asset.GetSectionName=function() return name('GoDouglas') end
function core(id,path)
 local c=obj(path)
 c.GetQuestID=function() coreReads=coreReads+1; return name(id) end
 c.GetQuestNameTextID=function() return name('internal') end
 c.GetSectionIndex=function() return 1 end
 c.GetBasisParameter=function() return {MQuestAssets=asset} end
 return c
end
first=core('Mq0700','/Core1'); second=core('Mq0410','/Core2')
trackedId='Mq0700'
sub=obj('/Subsystem'); sub.Data={LastTargetQuestID=name('Mq0700'), TargetQuestIDs={
 GetArrayNum=function() return trackedId and 1 or 0 end,
 ForEach=function(_,fn) if trackedId then fn(1,{get=function() return name(trackedId) end}) end end}}
sub.Cores={GetArrayNum=function() return 602 end, ForEach=function(_,fn)
 for i=1,600 do local c=core('Other'..i,'/Other'..i); fn(i,{get=function() return c end}) end
 fn(601,{get=function() return first end}); fn(602,{get=function() return second end})
end}
textSystem=obj('/Text'); textSystem.Helper={LocGameText=obj('/Strings')}
objects={['/Manager']=manager,['/Subsystem']=sub,['/Text']=textSystem,['/Core1']=first,['/Core2']=second}
StaticFindObject=function(path)
 if path:find('KismetStringTableLibrary') then return {IsRegisteredTableEntry=function() return true end} end
 if path:find('KismetTextLibrary') then return {TextFromStringTable=function(_,p,key) return name(translation or key) end} end
 return objects[path]
end
FName=function(x) return x end
FindAllOf=function(class)
 scans=scans+1
 if class=='BP_GamePlayDataManager_C' then return manager.valid and {manager} or {} end
 if class=='G01QuestSubsystem' then return {sub} end
 if class=='G01TextSubsystem' then return {textSystem} end
 error(class)
end
''')
lua.execute((scripts / 'main.lua').read_text(encoding='utf-8-sig'))
lua.execute(r'''
cycle(); assert(scans==3); assert(coreReads>=602); assert(output:find('QuestId = Mq0700'))
for _,field in ipairs({"YearsCount = 1051","GenerationCount = 1","TotalBattleWinCount = 65",
    "TotalBattleEscapeCount = 11","TotalBattleLoseCount = 0","EnemyForcePoint = 123","EnemyForceLevel ERROR",
    "GameDifficultyType = 3","MinEnemyForceLevel = 17","MaxEnemyForceLevel = 32",
    "CurrentLevelEnemyForcePoint = 0","NextLevelEnemyForcePoint = 150","MaxEnemyForcePoint = 7100"}) do
    assert(output:find(field,1,true),field)
end
accessor.GetGameDifficultyType=function() return 'EG01GameDifficultyType::CASUAL' end
accessor.GetMinEnemyForceLevel=function() error('unavailable') end
cycle(); assert(output:find('GameDifficultyType = 0') and output:find('MinEnemyForceLevel ERROR') and output:find('MaxEnemyForceLevel = 32'))
scans=0; coreReads=0; prints=0
cycle(); assert(scans==0); assert(coreReads<10); assert(prints==1); assert(output:find('--- end capture ---'))
sub.LastTargetQuestCore=first; trackedId=nil; coreReads=0
cycle(); assert(output:find('no-tracked-quest',1,true)); assert(coreReads==0 and not output:find('QuestId ='))
trackedId='Mq0410'; translation='<MISSING STRING TABLE ENTRY>'
cycle(); assert(output:find('QuestId = Mq0410')); assert(coreReads>=602)
assert(not output:find('MISSING STRING') and not output:find('QuestTitleLocalized ='))
translation='Recovered'; cycle(); assert(output:find('QuestTitleLocalized = Recovered'))
sub.Data.LastTargetQuestID=name(trackedId)
sub.LastTargetQuestCore=nil
scans=0; manager.valid=false; cycle(); assert(scans>0); assert(output:find('Expected one valid manager'))
manager.valid=true; translation='After reload'; cycle(); assert(output:find('PeriodBattleCount = 24'))
assert(output:find('QuestTitleLocalized = After reload'))
enabled=false; tick(); gameTick(); scans=0; cycle(); assert(scans==0)
enabled=true; clock=1010; cycle(); assert(scans==0)
local manuals=0
print=function(s)
 assert(not inGame and s:find("CaptureMode = manual") and s:find("QuestStepId = GoDouglas"))
 assert(s:find("GameDifficultyType = 0") and not s:find("QuestCandidate") and not s:find("QuestColumn"))
 manuals=manuals+1
end
scans=0; coreReads=0
keys[Key.F6](); keys[Key.F6](); gameTick(); tick(); gameTick(); tick()
assert(manuals==2 and scans==0 and coreReads<20)
enabled=true; clock=1000; keys[Key.F6](); gameTick(); tick(); assert(manuals==3)
''')
print('PASS: syntax, warm/cached captures, quest switch, invalid manager, disable/expiry, off-thread buffered output')
