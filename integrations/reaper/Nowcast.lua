-- Load through Actions > ReaScript: Load, then Run. No project contents are read.
local bridge = '__NOWCAST_BRIDGE__'
local bridge_ansi = '__NOWCAST_BRIDGE_ANSI__'
local started = os.time()*1000
local last = -100
local function quote(s) return '"'..tostring(s):gsub('\\','\\\\'):gsub('"','\\"'):gsub('[%z\1-\31]', ' ')..'"' end
local function tick()
  local now = reaper.time_precise()
  if now-last>=5 then
    last=now
    local name = reaper.GetProjectName(0)
    if name=='' then name='Несохранённый проект' end
    name=name:match('[^/\\]+$') or name
    local play=reaper.GetPlayState()
    local mode=(play & 4)~=0 and 'Запись' or (play & 1)~=0 and 'Воспроизведение' or (play & 2)~=0 and 'Пауза' or 'Работает над проектом'
    local state=string.format('%.1f BPM · %d дорожек · %s',reaper.Master_GetTempo(),reaper.CountTracks(0),mode)
    local target=bridge..'/reaper.json';local f=io.open(target..'.tmp','w')
    if not f then target=bridge_ansi..'/reaper.json';f=io.open(target..'.tmp','w') end
    if f then f:write('{"Title":'..quote(name)..',"State":'..quote(state)..',"Updated":'..os.time()*1000 ..',"Started":'..started..',"Paused":false}');f:close();os.remove(target);os.rename(target..'.tmp',target) end
  end
  reaper.defer(tick)
end
tick()
