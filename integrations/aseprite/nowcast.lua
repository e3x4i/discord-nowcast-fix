local target = '__NOWCAST_BRIDGE_ANSI__/aseprite.json'
if nowcastTimer then nowcastTimer:stop() end
nowcastTimer = Timer{interval=5, ontick=function()
    local sprite = app.sprite
    if not sprite then return end
    local title = app.fs.fileName(sprite.filename)
    local f = io.open(target..'.tmp','w')
    if f then
        f:write(json.encode{Title=title ~= '' and title or 'Новый спрайт', State=sprite.width..' × '..sprite.height..' · '..#sprite.frames..' кадров', Updated=os.time()*1000})
        f:close()
        os.remove(target)
        os.rename(target..'.tmp',target)
    end
end}
nowcastTimer:start()
