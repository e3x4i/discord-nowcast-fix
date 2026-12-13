#name=Nowcast Local Presence
import general, mixer, transport
import os, json, time
BRIDGE = '__NOWCAST_BRIDGE__'
started = int(time.time()*1000)
last = 0
def OnIdle():
    global last
    now=time.time()
    if now-last<5: return
    last=now
    try:
        title = general.getProjectTitle() if hasattr(general,'getProjectTitle') else 'FL Studio'
        title = os.path.basename(title) or 'Несохранённый проект'
        mode='Запись' if transport.isRecording() else 'Воспроизведение' if transport.isPlaying() else 'Работает над проектом'
        state='{} BPM · {}'.format(round(mixer.getCurrentTempo(),1),mode)
        os.makedirs(BRIDGE,exist_ok=True)
        target=os.path.join(BRIDGE,'fl-studio.json'); tmp=target+'.tmp'
        with open(tmp,'w',encoding='utf-8') as f: json.dump(dict(Title=title,State=state,Updated=int(now*1000),Started=started,Paused=False),f)
        os.replace(tmp,target)
    except Exception: pass
