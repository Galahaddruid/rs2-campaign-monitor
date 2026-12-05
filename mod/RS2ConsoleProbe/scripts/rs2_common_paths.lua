-- UE4SS 3.0.1 layout: Win64/Mods/RS2ConsoleProbe/scripts.
-- UE4SS 4.0.0 layout: Win64/ue4ss/Mods/RS2ConsoleProbe/scripts.
local source = debug.getinfo(1, "S").source:gsub("^@", ""):gsub("\\", "/")
local scripts = source:match("^(.*)/[^/]+$")
local modRoot = scripts and scripts:match("^(.*)/[Mm]ods/RS2ConsoleProbe/[Ss]cripts$")
local win64 = modRoot and (modRoot:match("^(.*)/[Uu][Ee]4[Ss][Ss]$") or modRoot)
assert(win64 and (win64:match("^%a:/") or win64:match("^//")),
    "RS2Monitor: cannot resolve mod location. Install in Game/Binaries/Win64/Mods/RS2ConsoleProbe/scripts or Game/Binaries/Win64/ue4ss/Mods/RS2ConsoleProbe/scripts.")
return { scripts = scripts, win64 = win64 }
