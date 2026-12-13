obs=obslua
local bridge='__NOWCAST_BRIDGE__'
local bridge_ansi='__NOWCAST_BRIDGE_ANSI__'
local started=os.time()*1000
local function quote(s) return '"'..tostring(s):gsub('\\','\\\\'):gsub('"','\\"'):gsub('[%z\1-\31]',' ')..'"' end
local function tick()
  local scene=obs.obs_frontend_get_current_scene()
  local name=scene and obs.obs_source_get_name(scene) or 'Без сцены'
  if scene then obs.obs_source_release(scene) end
  local stream=obs.obs_frontend_streaming_active(); local recording=obs.obs_frontend_recording_active()
  local state=stream and (recording and 'В эфире · запись' or 'В эфире') or recording and 'Запись' or 'Подготовка эфира'
  local target=bridge..'/obs-studio.json';local f=io.open(target..'.tmp','w')
  if not f then target=bridge_ansi..'/obs-studio.json';f=io.open(target..'.tmp','w') end
  if f then f:write('{"Title":'..quote(name)..',"State":'..quote(state)..',"Updated":'..os.time()*1000 ..',"Started":'..started..',"Paused":false}');f:close();os.remove(target);os.rename(target..'.tmp',target) end
end
function script_description() return 'Nowcast: текущая сцена, эфир и запись. Только локальные данные; без ключа трансляции.' end
function script_load(settings) obs.timer_add(tick,5000);tick() end
function script_unload() obs.timer_remove(tick) end
