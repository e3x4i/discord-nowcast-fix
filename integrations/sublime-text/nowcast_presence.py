import sublime
import sublime_plugin
# NOWCAST_PYTHON_WRITER

running = False

def tick():
    if not running:
        return
    window = sublime.active_window()
    view = window.active_view() if window else None
    if view and view.file_name():
        syntax = view.syntax()
        publish('sublime-text', os.path.basename(view.file_name()), syntax.name if syntax else 'Текст')
    sublime.set_timeout(tick, 5000)

def plugin_loaded():
    global running
    running = True
    tick()

def plugin_unloaded():
    global running
    running = False
