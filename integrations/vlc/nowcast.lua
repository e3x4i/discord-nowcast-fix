local target = '__NOWCAST_BRIDGE_ANSI__/vlc.json'
local function quote(s)
    return '"'..s:gsub('[%c]', ' '):gsub('\\','\\\\'):gsub('"','\\"')..'"'
end
-- VLC interrupts mwait when unloading this interface.
while true do
    local item = vlc.input.item()
    local state = vlc.playlist.status()
    if item and (state == 'playing' or state == 'paused') then
        local meta = item:metas()
        local title = meta.title or item:name()
        -- A file or stream location may include credentials or query parameters.
        if title and not title:find('://', 1, true) then
            title = title:match('[^/\\]+$') or title
            local file = io.open(target..'.tmp','wb')
            if file then
                file:write('{"Title":'..quote(title)..',"State":'..quote(meta.artist or (state=='paused' and 'Пауза' or 'Воспроизведение'))..',"Paused":'..tostring(state=='paused')..',"Updated":'..os.time()..'000}')
                file:close()
                os.remove(target)
                os.rename(target..'.tmp',target)
            end
        end
    end
    vlc.misc.mwait(vlc.misc.mdate()+4000000)
end
