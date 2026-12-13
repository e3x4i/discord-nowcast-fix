@tool
extends EditorPlugin

var elapsed := 5.0
func _process(delta: float) -> void:
    elapsed += delta
    if elapsed < 5.0:
        return
    elapsed = 0.0
    var scene := get_editor_interface().get_edited_scene_root()
    if scene == null:
        return
    var target := __NOWCAST_JSON_PATH__ + "/godot.json"
    var temp := target + "." + str(OS.get_process_id()) + ".tmp"
    var out := FileAccess.open(temp, FileAccess.WRITE)
    if out == null:
        return
    out.store_string(JSON.stringify({"Title": str(ProjectSettings.get_setting("application/config/name", "Godot")), "State": str(scene.name), "Updated": int(Time.get_unix_time_from_system()*1000)}))
    out.close()
    DirAccess.rename_absolute(temp, target)
