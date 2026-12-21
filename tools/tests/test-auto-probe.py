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
sub=obj('/Subsystem'); sub.Data={LastTargetQuestID=name('Mq0700'), TargetQuestIDs={GetArrayNum=function() return 0 end, ForEach=function() end}}
sub.Cores={GetArrayNum=function() return 602 end, ForEach=function(_,fn)
 for i=1,600 do local c=core('Other'..i,'/Other'..i); fn(i,{get=function() return c end}) end
 fn(601,{get=function() return first end}); fn(602,{get=function() return second end})
end}
textSystem=obj('/Text'); textSystem.Helper={LocGameText=obj('/Strings')}
objects={['/Manager']=manager,['/Subsystem']=sub,['/Text']=textSystem,['/Core1']=first,['/Core2']=second}
StaticFindObject=function(path)
 if path:find('KismetStringTableLibrary') then return {IsRegisteredTableEntry=function() return true end} end
 if path:find('KismetTextLibrary') then return {TextFromStringTable=function(_,p,key) return name(key) end} end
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
scans=0; coreReads=0; prints=0
cycle(); assert(scans==0); assert(coreReads<10); assert(prints==1); assert(output:find('--- end capture ---'))
sub.Data.LastTargetQuestID=name('Mq0410'); cycle(); assert(output:find('QuestId = Mq0410')); assert(coreReads>=602)
scans=0; manager.valid=false; cycle(); assert(scans>0); assert(output:find('found 0'))
manager.valid=true; cycle(); assert(output:find('PeriodBattleCount = 24'))
enabled=false; tick(); gameTick(); scans=0; cycle(); assert(scans==0)
enabled=true; clock=1010; cycle(); assert(scans==0)
''')
print('PASS: syntax, warm/cached captures, quest switch, invalid manager, disable/expiry, off-thread buffered output')
