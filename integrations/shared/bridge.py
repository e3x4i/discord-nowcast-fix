import json
import os
import tempfile
import time

BRIDGE = '__NOWCAST_BRIDGE__'

def publish(app, title, state, paused=False):
    target = os.path.join(BRIDGE, app + '.json')
    try:
        os.makedirs(BRIDGE, exist_ok=True)
        with tempfile.NamedTemporaryFile(mode='w', encoding='utf-8', dir=BRIDGE, delete=False) as out:
            temporary = out.name
            json.dump(dict(Title=title or app, State=state, Updated=int(time.time()*1000), Paused=paused), out)
        try:
            os.replace(temporary, target)
        finally:
            if os.path.exists(temporary):
                os.remove(temporary)
    except OSError:
        pass

