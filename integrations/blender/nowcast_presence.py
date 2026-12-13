bl_info = {"name":"Nowcast Local Presence", "author":"Nowcast", "version":(1,0,0), "blender":(3,6,0), "category":"System"}
import bpy, json, os, time
from bpy.app.handlers import persistent
BRIDGE = '__NOWCAST_BRIDGE__'
started = int(time.time()*1000)
rendering = False
@persistent
def render_start(*args):
    global rendering
    rendering = True
@persistent
def render_end(*args):
    global rendering
    rendering = False
def tick():
    try:
        scene = bpy.context.scene
        if scene:
            title = os.path.basename(bpy.data.filepath) or 'Несохранённый проект'
            state = '{} · кадр {} · {}'.format(scene.name, scene.frame_current, 'Рендер' if rendering else bpy.context.mode)
            os.makedirs(BRIDGE, exist_ok=True)
            target = os.path.join(BRIDGE,'blender.json'); tmp=target+'.tmp'
            with open(tmp,'w',encoding='utf-8') as f: json.dump(dict(Title=title,State=state,Updated=int(time.time()*1000),Started=started,Paused=False),f)
            os.replace(tmp,target)
    except Exception: pass
    return 5.0
def register():
    if not bpy.app.timers.is_registered(tick): bpy.app.timers.register(tick,first_interval=1,persistent=True)
    for handlers, fn in [(bpy.app.handlers.render_pre,render_start),(bpy.app.handlers.render_complete,render_end),(bpy.app.handlers.render_cancel,render_end)]:
        if fn not in handlers: handlers.append(fn)
def unregister():
    if bpy.app.timers.is_registered(tick): bpy.app.timers.unregister(tick)
    for handlers, fn in [(bpy.app.handlers.render_pre,render_start),(bpy.app.handlers.render_complete,render_end),(bpy.app.handlers.render_cancel,render_end)]:
        if fn in handlers: handlers.remove(fn)
