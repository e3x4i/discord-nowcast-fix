local target = '__NOWCAST_BRIDGE_ANSI__/renoise.json'
local function quote(s)
    return '"'..s:gsub('[%c]', ' '):gsub('\\','\\\\'):gsub('"','\\"')..'"'
end
local function tick()
    local song = renoise.song()
    if not song then return end
    local name = song.file_name:match('[^/\\]+$') or 'Новая композиция'
    local state = string.format('%.1f BPM · %s',song.transport.bpm,song.transport.playing and 'Воспроизведение' or 'Редактор')
    local f = io.open(target..'.tmp','wb')
    if f then
        f:write('{"Title":'..quote(name)..',"State":'..quote(state)..',"Updated":'..os.time()..'000}')
        f:close()
        os.remove(target)
        os.rename(target..'.tmp',target)
    end
end
renoise.tool():add_timer(tick, 5000)
