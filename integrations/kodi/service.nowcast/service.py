import xbmc
# NOWCAST_PYTHON_WRITER
monitor = xbmc.Monitor()
while not monitor.abortRequested():
    if xbmc.getCondVisibility('Player.HasMedia'):
        title = xbmc.getInfoLabel('Player.Title')
        if title:
            paused = xbmc.getCondVisibility('Player.Paused')
            publish('kodi', title, 'Пауза' if paused else xbmc.getInfoLabel('Player.Time') + ' / ' + xbmc.getInfoLabel('Player.Duration'), paused)
    if monitor.waitForAbort(4):
        break
