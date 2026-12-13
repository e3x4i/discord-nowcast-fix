local utils = require 'mp.utils'
local target = '__NOWCAST_BRIDGE_ANSI__/mpv.json'
local function tick()
    if mp.get_property_native('idle-active') then return end
    local title = mp.get_property('media-title', '')
    if title == '' or title:find('://', 1, true) then return end
    local paused = mp.get_property_native('pause')
    local state = paused and 'Пауза' or mp.get_property_osd('time-pos', '')
    local f = io.open(target..'.tmp','wb')
    if f then
        f:write(utils.format_json({Title=title,State=state,Paused=paused,Updated=os.time()*1000}))
        f:close()
        os.remove(target)
        os.rename(target..'.tmp',target)
    end
end
mp.add_periodic_timer(4,tick)
